using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Domain;
using PathLens.Domain.Metrics;
using PathLens.Domain.Topology;

namespace PathLens.Application.Links;

/// <summary>
/// <c>GET /api/links/metrics</c> (Baseline §4.3, §7.1; Metrics.md R2, R3). For each link: both
/// directions measured at the <c>a</c> end, the <c>a</c>-end probe (dst = <c>b</c> node) and, when the
/// <c>b</c> end is a router (L2, L3), the reverse probe. Statuses (D-023): <c>not_available</c> when the
/// catalogue has no PromQL, <c>no_data</c> when the series is missing, NaN, infinite or negative
/// (edge cases 4, 7), <c>stale</c> when the newest sample is older than <c>StaleFactor × scrape interval</c>
/// (edge case 5), else <c>ok</c>. Only <c>ok</c> values are returned; the others are <c>null</c>.
/// </summary>
public sealed class LinkMetricsService(
    ITopologyRepository repository,
    IMetricsReader reader,
    IOptions<MetricsOptions> metricsOptions,
    TimeProvider timeProvider)
{
    public async Task<Result<LinkMetricsSnapshot>> GetLinkMetricsAsync(
        IReadOnlyList<string>? linkIds, CancellationToken cancellationToken)
    {
        var result = await ReadAsync(linkIds, cancellationToken);
        return result.IsSuccess
            ? Result<LinkMetricsSnapshot>.Success(result.Value.Snapshot)
            : Result<LinkMetricsSnapshot>.Failure(result.Error);
    }

    /// <summary>The metrics and the topology they were read for (used by the map colours too).</summary>
    public async Task<Result<(TopologySnapshot Topology, LinkMetricsSnapshot Snapshot)>> ReadAsync(
        IReadOnlyList<string>? linkIds, CancellationToken cancellationToken)
    {
        var requested = linkIds?.Where(id => id.Length > 0).Distinct(StringComparer.Ordinal).ToList() ?? [];
        var badIds = requested.Where(id => !LinkId.IsValid(id)).ToList();
        if (badIds.Count > 0)
        {
            return Error.Validation(new Dictionary<string, string[]> { ["link_ids"] = [$"not link IDs: {string.Join(", ", badIds)}"] });
        }

        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var topology = await repository.GetTopologyAsync(cancellationToken);
        var unknown = requested.FirstOrDefault(id => topology.Links.All(l => l.Id != id));
        if (unknown is not null)
        {
            return new Error(ErrorCodes.UnknownLink, "Unknown link", $"Link '{unknown}' is not in the topology.");
        }

        var links = requested.Count == 0 ? topology.Links : topology.Links.Where(l => requested.Contains(l.Id)).ToList();
        var routers = topology.Nodes.Where(n => n.Type == NodeType.Router).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);

        // a-end interfaces: node + device. Probes: (src_if, dst).
        var interfaces = links.Select(l => Target(("node", l.ANodeId), ("device", Ifname(l.AInterfaceId)))).ToList();
        var probes = links
            .SelectMany(l => routers.Contains(l.BNodeId)
                ? new[] { (Link: l, SrcIf: l.AInterfaceId, Dst: l.BNodeId), (Link: l, SrcIf: l.BInterfaceId, Dst: l.ANodeId) }
                : new[] { (Link: l, SrcIf: l.AInterfaceId, Dst: l.BNodeId) })
            .ToList();
        var probeTargets = probes.Select(p => Target(("src_if", p.SrcIf), ("dst", p.Dst))).ToList();

        var txTask = reader.ReadAsync("tx_bps", interfaces, cancellationToken);
        var rxTask = reader.ReadAsync("rx_bps", interfaces, cancellationToken);
        var lossTask = reader.ReadAsync("loss_pct", probeTargets, cancellationToken);
        var latencyTask = reader.ReadAsync("latency_ms", probeTargets, cancellationToken);
        var qdiscTask = reader.ReadAsync("qdisc_drops", interfaces, cancellationToken);
        await Task.WhenAll(txTask, rxTask, lossTask, latencyTask, qdiscTask);

        var now = timeProvider.GetUtcNow();
        var (tx, rx, loss, latency, qdisc) = (await txTask, await rxTask, await lossTask, await latencyTask, await qdiscTask);

        var entries = links.Select((link, i) =>
        {
            var aToB = Direction(link.ANodeId, link.BNodeId, tx, i, link.CapacityMbps, now);
            var bToA = Direction(link.BNodeId, link.ANodeId, rx, i, link.CapacityMbps, now);
            var freshUtil = new[] { aToB, bToA }.Where(d => d.Status == ValueStatus.Ok).Select(d => d.UtilPct!.Value).ToList();

            var linkProbes = probes
                .Select((p, j) => (p, j))
                .Where(x => x.p.Link.Id == link.Id)
                .Select(x =>
                {
                    var (lossValue, lossStatus) = Read(loss, x.j, now);
                    var (latencyValue, _) = Read(latency, x.j, now);
                    return new ProbeMetrics(x.p.SrcIf, x.p.Dst, Round(lossValue), Round(latencyValue), lossStatus);
                })
                .ToList();

            var (qdiscValue, qdiscStatus) = Read(qdisc, i, now);
            return new LinkMetricsEntry(
                link.Id,
                link.CapacityMbps,
                link.AInterfaceId,
                [aToB, bToA],
                freshUtil.Count > 0 ? freshUtil.Max() : null,
                linkProbes,
                Round(qdiscValue),
                qdiscStatus);
        }).ToList();

        var options = metricsOptions.Value;
        return (topology, new LinkMetricsSnapshot(now, options.RateWindowSeconds, options.LossWindowSeconds, entries));
    }

    private DirectionMetrics Direction(string from, string to, MetricReadResult counter, int index, int capacityMbps, DateTimeOffset now)
    {
        var (bps, status) = Read(counter, index, now);
        if (status != ValueStatus.Ok)
        {
            return new DirectionMetrics(from, to, null, null, status);
        }

        var (utilPct, utilStatus) = UtilisationCalculator.Calculate(bps, capacityMbps);
        return new DirectionMetrics(from, to, Round(bps), utilPct, utilStatus);
    }

    /// <summary>The value and its status (D-023). Only an <c>ok</c> value is returned.</summary>
    private (double? Value, ValueStatus Status) Read(MetricReadResult result, int index, DateTimeOffset now)
    {
        if (!result.Available)
        {
            return (null, ValueStatus.NotAvailable);
        }

        var reading = result.Readings[index];
        if (reading.Value is not double value || reading.SampleTime is not { } sampleTime
            || !double.IsFinite(value) || value < 0)
        {
            return (null, ValueStatus.NoData);
        }

        var maxAge = TimeSpan.FromSeconds(metricsOptions.Value.StaleFactor * result.ScrapeIntervalSeconds);
        return now - sampleTime > maxAge ? (null, ValueStatus.Stale) : (value, ValueStatus.Ok);
    }

    private static double? Round(double? value) => value is double v ? Rounding.Round3(v) : null;

    private static string Ifname(string interfaceId) => interfaceId[(interfaceId.IndexOf(':') + 1)..];

    private static IReadOnlyDictionary<string, string> Target(params (string Role, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Role, p => p.Value, StringComparer.Ordinal);
}
