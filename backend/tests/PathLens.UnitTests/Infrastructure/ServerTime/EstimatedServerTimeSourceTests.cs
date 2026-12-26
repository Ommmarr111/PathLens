using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Application.Links;
using PathLens.Application.Options;
using PathLens.Domain.Topology;
using PathLens.Domain.Traces;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.ServerTime;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Infrastructure.ServerTime;

public class EstimatedServerTimeSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>checkout → database = L5, L2, L3, L6 (Baseline §3).</summary>
    private sealed class Lab : ITopologyRepository, IPathFinder
    {
        public Task<TopologyMeta?> GetMetaAsync(CancellationToken cancellationToken) =>
            Task.FromResult<TopologyMeta?>(new TopologyMeta("v6", "sha256:00", Now));

        public Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken) => Task.FromResult(new TopologySnapshot(
            "v6",
            [
                new Node("R1", NodeType.Router, [], []), new Node("R2", NodeType.Router, [], []), new Node("R3", NodeType.Router, [], []),
                new Node("checkout", NodeType.Host, [], []), new Node("database", NodeType.Host, [], []),
            ],
            [
                new Link("L2", "R1:eth0", "R2:eth0", 10, null), new Link("L3", "R1:eth1", "R3:eth0", 10, null),
                new Link("L5", "R2:eth1", "checkout:eth0", 100, null), new Link("L6", "R3:eth1", "database:eth0", 100, null),
            ]));

        public Task<Monitoring?> GetMonitoringAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(IReadOnlyCollection<string> aliases, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
            IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<PathHop>> FindPathAsync(string fromNode, string toNode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PathHop>>(fromNode == "checkout" && toNode == "database"
                ?
                [
                    new PathHop(1, "L5", "checkout", "checkout:eth0", "R2:eth1", "R2", 100),
                    new PathHop(2, "L2", "R2", "R2:eth0", "R1:eth0", "R1", 10),
                    new PathHop(3, "L3", "R1", "R1:eth1", "R3:eth0", "R3", 10),
                    new PathHop(4, "L6", "R3", "R3:eth1", "database:eth0", "database", 100),
                ]
                : []);
    }

    /// <summary>Latency per probe source interface; everything else fresh and zero.</summary>
    private sealed class Latencies(Func<string, double?> latencyOf, Exception? fail = null) : IMetricsReader
    {
        public Task<MetricReadResult> ReadAsync(string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken)
        {
            if (fail is not null)
            {
                throw fail;
            }

            var readings = targets.Select(t => canonical == "latency_ms"
                ? new MetricReading(latencyOf(t["src_if"]), Now.AddSeconds(-1))
                : new MetricReading(0, Now.AddSeconds(-1))).ToList();
            return Task.FromResult(new MetricReadResult(canonical != "qdisc_drops", 1, readings));
        }
    }

    private static EstimatedServerTimeSource Source(IMetricsReader reader)
    {
        var lab = new Lab();
        return new EstimatedServerTimeSource(
            lab,
            new LinkMetricsService(lab, reader, MsOptions.Create(new MetricsOptions()), new FixedTime()),
            NullLogger<EstimatedServerTimeSource>.Instance);
    }

    private static ServerTimeRequest Request(double clientMs, string to = "database")
    {
        var start = Now.AddSeconds(-5);
        return new ServerTimeRequest(new SpanTiming("4bf92f3577b34da6a3ce929d0e0e4736", "00f067aa0ba902b7", start, start.AddTicks((long)(clientMs * 10_000))), "checkout", to);
    }

    [Fact]
    public async Task GetServerTimesAsync_SumsTheAEndRttOfEachLinkOnThePath()
    {
        // a-end probes: L5 R2:eth1, L2 R1:eth0, L3 R1:eth1, L6 R3:eth1. Reverse probes (R2:eth0, R3:eth0) are not used.
        var rtt = new Dictionary<string, double> { ["R2:eth1"] = 0.5, ["R1:eth0"] = 1.25, ["R1:eth1"] = 1.25, ["R3:eth1"] = 0.5, ["R2:eth0"] = 99, ["R3:eth0"] = 99 };

        var results = await Source(new Latencies(s => rtt[s])).GetServerTimesAsync([Request(12.4)], CancellationToken.None);

        Assert.Equal(ServerMsStatus.Estimated, results[0].Status);
        Assert.Equal(8.9, results[0].ServerMs);   // 12.4 − 3.5
    }

    [Fact]
    public async Task GetServerTimesAsync_EstimateNotPositive_IsOutOfBounds()
    {
        var results = await Source(new Latencies(_ => 1.0)).GetServerTimesAsync([Request(3.5)], CancellationToken.None);

        Assert.Equal(ServerMsStatus.OutOfBounds, results[0].Status);
    }

    [Fact]
    public async Task GetServerTimesAsync_OneProbeMissing_IsSourceUnavailable()
    {
        var results = await Source(new Latencies(s => s == "R1:eth1" ? null : 0.5)).GetServerTimesAsync([Request(12.4)], CancellationToken.None);

        Assert.Equal(ServerMsStatus.SourceUnavailable, results[0].Status);
        Assert.Null(results[0].ServerMs);
    }

    [Fact]
    public async Task GetServerTimesAsync_NoPath_IsSourceUnavailable()
    {
        var results = await Source(new Latencies(_ => 0.5)).GetServerTimesAsync([Request(12.4, to: "dns")], CancellationToken.None);

        Assert.Equal(ServerMsStatus.SourceUnavailable, results[0].Status);
    }

    [Fact]
    public async Task GetServerTimesAsync_PrometheusDown_IsSourceUnavailableNotAnError()
    {
        var reader = new Latencies(_ => 0.5, new UpstreamUnavailableException("Prometheus", "down"));

        var results = await Source(reader).GetServerTimesAsync([Request(12.4), Request(5)], CancellationToken.None);

        Assert.All(results, r => Assert.Equal(ServerMsStatus.SourceUnavailable, r.Status));
    }
}
