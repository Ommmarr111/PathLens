using Microsoft.Extensions.Options;
using PathLens.Application.Common;
using PathLens.Application.Links;
using PathLens.Application.Options;
using PathLens.Domain.Metrics;

namespace PathLens.Application.Topology;

/// <summary>
/// <c>GET /api/topology/health</c>: map colours (Baseline §4.3, display only). Uses the same readings as
/// <c>/api/links/metrics</c> and the Domain evaluators with the <c>TopologyHealth:*</c> thresholds.
/// </summary>
public sealed class TopologyHealthService(LinkMetricsService linkMetrics, IOptions<TopologyHealthOptions> options)
{
    public async Task<Result<TopologyHealthReport>> GetHealthAsync(CancellationToken cancellationToken)
    {
        var read = await linkMetrics.ReadAsync(null, cancellationToken);
        if (!read.IsSuccess)
        {
            return read.Error;
        }

        var (topology, snapshot) = read.Value;
        var thresholds = new HealthThresholds(options.Value.WarningUtilPct, options.Value.CriticalUtilPct, options.Value.CriticalLossPct);

        var links = snapshot.Links.Select(link =>
        {
            var aEnd = link.Probes.First(p => p.SrcIf == link.MeasuredAt);
            var reverse = link.Probes.FirstOrDefault(p => p.SrcIf != link.MeasuredAt);
            return LinkHealthEvaluator.Evaluate(
                new LinkSignals(
                    link.LinkId,
                    new UtilReading(link.Directions[0].UtilPct, link.Directions[0].Status),
                    new UtilReading(link.Directions[1].UtilPct, link.Directions[1].Status),
                    new ProbeReading(aEnd.LossPct, aEnd.Status),
                    reverse is null ? null : new ProbeReading(reverse.LossPct, reverse.Status)),
                thresholds);
        }).ToList();

        var allProbes = snapshot.Links.SelectMany(l => l.Probes).ToList();
        var nodes = topology.Nodes
            .Select(node => NodeHealthEvaluator.Evaluate(
                node.Id,
                allProbes.Where(p => p.Dst == node.Id).Select(p => new ProbeReading(p.LossPct, p.Status)).ToList()))
            .ToList();

        return new TopologyHealthReport(snapshot.Time, links, nodes);
    }
}

/// <summary>OpenAPI <c>TopologyHealth</c>.</summary>
public sealed record TopologyHealthReport(DateTimeOffset Time, IReadOnlyList<LinkHealth> Links, IReadOnlyList<NodeHealth> Nodes);
