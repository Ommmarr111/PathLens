using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Links;
using PathLens.Application.Options;
using PathLens.Application.Topology;
using PathLens.Domain.Metrics;
using PathLens.Domain.Topology;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Application.Links;

public class LinkMetricsServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>L2 (R1:eth0 – R2:eth0, router–router) and L5 (R2:eth1 – checkout:eth0).</summary>
    private sealed class Lab(bool seeded = true) : ITopologyRepository
    {
        public Task<TopologyMeta?> GetMetaAsync(CancellationToken cancellationToken) =>
            Task.FromResult(seeded ? new TopologyMeta("v6", "sha256:00", Now) : null);

        public Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken) => Task.FromResult(new TopologySnapshot(
            "v6",
            [
                new Node("R1", NodeType.Router, [], []),
                new Node("R2", NodeType.Router, [], []),
                new Node("checkout", NodeType.Host, ["checkout"], []),
            ],
            [
                new Link("L2", "R1:eth0", "R2:eth0", 10, null),
                new Link("L5", "R2:eth1", "checkout:eth0", 100, null),
            ]));

        public Task<Monitoring?> GetMonitoringAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(
            IReadOnlyCollection<string> aliases, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

        public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
            IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>Answers each metric from a function of the target; records the targets it was asked for.</summary>
    private sealed class FakeReader : IMetricsReader
    {
        public Dictionary<string, Func<IReadOnlyDictionary<string, string>, MetricReading>> Metrics { get; } = new();

        public Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> Asked { get; } = new();

        public Task<MetricReadResult> ReadAsync(
            string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken)
        {
            lock (Asked)
            {
                Asked[canonical] = targets;
            }

            return Task.FromResult(Metrics.TryGetValue(canonical, out var answer)
                ? new MetricReadResult(true, 1, targets.Select(answer).ToList())
                : new MetricReadResult(false, 1, targets.Select(_ => new MetricReading(null, null)).ToList()));
        }
    }

    private static MetricReading Fresh(double value) => new(value, Now.AddSeconds(-1));

    private static FakeReader AllFresh()
    {
        var reader = new FakeReader();
        reader.Metrics["tx_bps"] = t => Fresh(t["node"] == "R1" ? 8_400_000 : 1_000_000);
        reader.Metrics["rx_bps"] = _ => Fresh(1_200_000);
        reader.Metrics["loss_pct"] = _ => Fresh(0);
        reader.Metrics["latency_ms"] = _ => Fresh(0.4204);
        return reader;
    }

    private static LinkMetricsService Service(FakeReader reader, bool seeded = true) =>
        new(new Lab(seeded), reader, MsOptions.Create(new MetricsOptions()), new FixedTime());

    private static async Task<LinkMetricsSnapshot> Snapshot(FakeReader reader, params string[] links) =>
        (await Service(reader).GetLinkMetricsAsync(links, CancellationToken.None)).Value;

    [Fact]
    public async Task GetLinkMetricsAsync_FreshValues_MatchContractExample()
    {
        var l2 = (await Snapshot(AllFresh(), "L2")).Links.Single();

        Assert.Equal("R1:eth0", l2.MeasuredAt);
        Assert.Equal(new DirectionMetrics("R1", "R2", 8_400_000, 84.0, ValueStatus.Ok), l2.Directions[0]);
        Assert.Equal(new DirectionMetrics("R2", "R1", 1_200_000, 12.0, ValueStatus.Ok), l2.Directions[1]);
        Assert.Equal(84.0, l2.UtilPctMax);
        Assert.Null(l2.QdiscDropsPerS);
        Assert.Equal(ValueStatus.NotAvailable, l2.QdiscStatus);
    }

    [Fact]
    public async Task GetLinkMetricsAsync_RouterToRouterLink_HasReverseProbe()
    {
        var snapshot = await Snapshot(AllFresh());

        Assert.Equal([("R1:eth0", "R2"), ("R2:eth0", "R1")], snapshot.Links[0].Probes.Select(p => (p.SrcIf, p.Dst)));
        Assert.Equal([("R2:eth1", "checkout")], snapshot.Links[1].Probes.Select(p => (p.SrcIf, p.Dst)));
        Assert.Equal(0.42, snapshot.Links[0].Probes[0].LatencyMs);
    }

    [Fact]
    public async Task GetLinkMetricsAsync_AsksForTheAEndInterfaceByNodeAndDevice()
    {
        var reader = AllFresh();
        await Snapshot(reader);

        Assert.Equal(
            [("R1", "eth0"), ("R2", "eth1")],
            reader.Asked["tx_bps"].Select(t => (t["node"], t["device"])));
    }

    [Theory]
    [InlineData(-5, "no_data")]          // edge case 7
    [InlineData(double.NaN, "no_data")]  // edge case 7
    public async Task GetLinkMetricsAsync_BadValue_IsNoData(double value, string expected)
    {
        var reader = AllFresh();
        reader.Metrics["tx_bps"] = _ => Fresh(value);

        var direction = (await Snapshot(reader, "L2")).Links[0].Directions[0];

        Assert.Equal(expected == "no_data" ? ValueStatus.NoData : ValueStatus.Ok, direction.Status);
        Assert.Null(direction.Bps);
        Assert.Null(direction.UtilPct);
    }

    [Fact]
    public async Task GetLinkMetricsAsync_MissingSeries_IsNoData()
    {
        var reader = AllFresh();
        reader.Metrics["loss_pct"] = _ => new MetricReading(null, null);

        var probe = (await Snapshot(reader, "L5")).Links[0].Probes[0];

        Assert.Equal(ValueStatus.NoData, probe.Status);
        Assert.Null(probe.LossPct);
    }

    [Theory]
    [InlineData(5, ValueStatus.Ok)]      // 5 × 1 s scrape interval: still fresh
    [InlineData(6, ValueStatus.Stale)]   // edge case 5
    public async Task GetLinkMetricsAsync_SampleAge_DecidesStale(int ageSeconds, ValueStatus expected)
    {
        var reader = AllFresh();
        reader.Metrics["rx_bps"] = _ => new MetricReading(1_000, Now.AddSeconds(-ageSeconds));

        var direction = (await Snapshot(reader, "L2")).Links[0].Directions[1];

        Assert.Equal(expected, direction.Status);
        Assert.Equal(expected == ValueStatus.Ok ? 1_000 : null, direction.Bps);
    }

    [Theory]
    [InlineData("L22", ErrorCodes.UnknownLink)]
    [InlineData("l2", ErrorCodes.ValidationFailed)]
    [InlineData("", ErrorCodes.ValidationFailed)] // link_ids=L2, or link_ids=, (the contract's LinkId pattern)
    public async Task GetLinkMetricsAsync_BadLinkIds_ReturnErrors(string linkId, string code)
    {
        var result = await Service(AllFresh()).GetLinkMetricsAsync([linkId], CancellationToken.None);

        Assert.Equal(code, result.Error.Code);
    }

    [Fact]
    public async Task GetLinkMetricsAsync_NotSeeded_ReturnsTopologyNotLoaded()
    {
        var result = await Service(AllFresh(), seeded: false).GetLinkMetricsAsync(null, CancellationToken.None);

        Assert.Equal(ErrorCodes.TopologyNotLoaded, result.Error.Code);
    }

    [Fact]
    public async Task TopologyHealth_LossAndFailedProbe_ColourLinksAndNodes()
    {
        var reader = AllFresh();
        reader.Metrics["loss_pct"] = t => Fresh(t["src_if"] == "R2:eth1" ? 100 : t["src_if"] == "R2:eth0" ? 6.7 : 0);
        var service = new TopologyHealthService(Service(reader), MsOptions.Create(new TopologyHealthOptions()));

        var report = (await service.GetHealthAsync(CancellationToken.None)).Value;

        var l2 = report.Links.Single(l => l.LinkId == "L2");
        Assert.Equal(LinkHealthStatus.Critical, l2.Status);   // reverse probe 6.7 % and util 84 %
        Assert.Equal([HealthReason.Loss, HealthReason.Utilisation], l2.Reasons);
        Assert.Equal(LinkHealthStatus.Critical, report.Links.Single(l => l.LinkId == "L5").Status);
        Assert.Equal(NodeHealthStatus.Unreachable, report.Nodes.Single(n => n.NodeId == "checkout").Status);
        Assert.Equal(NodeHealthStatus.Reachable, report.Nodes.Single(n => n.NodeId == "R2").Status);
    }
}
