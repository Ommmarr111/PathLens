using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Application.Traces;
using PathLens.Domain.Topology;
using PathLens.Domain.Traces;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Application.Traces;

public class TraceRecordServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
    private const string Trace1 = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string Trace2 = "5c1e2f3577b34da6a3ce929d0e0e4736";

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeTraces(params SpanModel[] spans) : ITraceReader
    {
        public int? AskedTraceLimit { get; private set; }

        public Task<IReadOnlyList<SpanModel>> GetSpansAsync(string service, DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken)
        {
            AskedTraceLimit = traceLimit;
            return Task.FromResult<IReadOnlyList<SpanModel>>(spans);
        }

        public Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken)
        {
            var found = spans.Where(s => s.TraceId == traceId).ToList();
            return Task.FromResult(found.Count == 0
                ? Result<IReadOnlyList<SpanModel>>.Failure(new Error(ErrorCodes.UnknownTrace, "Unknown trace"))
                : Result<IReadOnlyList<SpanModel>>.Success(found));
        }
    }

    private sealed class FakeTopology(bool seeded = true, bool watched = true) : ITopologyRepository
    {
        private static readonly Dictionary<string, string> Aliases = new()
        {
            ["database"] = "database", ["10.0.6.10"] = "database",
        };

        public Task<TopologyMeta?> GetMetaAsync(CancellationToken cancellationToken) =>
            Task.FromResult(seeded ? new TopologyMeta("v6", "sha256:00", Now) : null);

        public Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<Monitoring?> GetMonitoringAsync(CancellationToken cancellationToken) =>
            Task.FromResult(watched ? new Monitoring("checkout", "checkout", "client", "database", "dns") : null);

        public Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(IReadOnlyCollection<string> aliases, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(
                aliases.Where(Aliases.ContainsKey).Distinct().ToDictionary(a => a, a => Aliases[a]));

        public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
            IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>C with 1 ms of path RTT.</summary>
    private sealed class OneMsRtt : IServerTimeSource
    {
        public ServerMsSource Source => ServerMsSource.Estimated;

        public List<ServerTimeRequest> Requests { get; } = [];

        public Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken)
        {
            Requests.AddRange(requests);
            return Task.FromResult<IReadOnlyList<ServerTimeResult>>(requests.Select(r => ServerTimeResult.FromEstimate(r.Span.ClientMs - 1)).ToList());
        }
    }

    private static long Ns(DateTimeOffset t) => (t - DateTimeOffset.UnixEpoch).Ticks * 100;

    private static SpanModel Db(string trace, string span, int secondsAgo, double ms, string? peer = "10.0.6.10", string service = "checkout")
    {
        var start = Ns(Now.AddSeconds(-secondsAgo));
        var attributes = new Dictionary<string, string> { ["db.system.name"] = "postgresql" };
        if (peer is not null)
        {
            attributes["server.address"] = peer;
        }

        return new SpanModel(trace, span, "aaaaaaaaaaaaaaaa", SpanKind.Client, start, start + (long)(ms * 1_000_000), service, attributes);
    }

    private static SpanModel Server(string trace, int secondsAgo) =>
        new(trace, "aaaaaaaaaaaaaaaa", null, SpanKind.Server, Ns(Now.AddSeconds(-secondsAgo)), Ns(Now.AddSeconds(-secondsAgo + 1)), "checkout",
            new Dictionary<string, string>());

    private static TraceRecordService Service(FakeTraces traces, OneMsRtt? source = null, bool seeded = true, bool watched = true) => new(
        traces,
        new FakeTopology(seeded, watched),
        source ?? new OneMsRtt(),
        MsOptions.Create(new TempoOptions
        {
            BaseUrl = "http://tempo:3200",
            Attributes = new TempoAttributesOptions { DbSystem = "db.system.name", PeerAddress = "server.address" },
        }),
        MsOptions.Create(new TraceRecordsOptions()),
        new FixedTime());

    [Fact]
    public async Task ListAsync_DbClientSpans_BecomeRecordsOldestFirst()
    {
        var traces = new FakeTraces(
            Server(Trace1, 30), Db(Trace1, "00f067aa0ba902b7", 30, 12.4), Db(Trace1, "11f067aa0ba902b7", 29, 3.5),
            new SpanModel(Trace1, "22f067aa0ba902b7", null, SpanKind.Client, Ns(Now.AddSeconds(-28)), Ns(Now.AddSeconds(-27)), "checkout",
                new Dictionary<string, string> { ["http.request.method"] = "GET" }));

        var list = (await Service(traces).ListAsync(null, null, null, CancellationToken.None)).Value;

        Assert.Equal(["00f067aa0ba902b7", "11f067aa0ba902b7"], list.Records.Select(r => r.SpanId));
        var first = list.Records[0];
        Assert.Equal(("checkout", "database"), (first.From, first.To));
        Assert.Equal(12.4, first.ClientMs);
        Assert.Equal(11.4, first.ServerMs);
        Assert.Equal(ServerMsSource.Estimated, first.ServerMsSource);
        Assert.Equal(ServerMsStatus.Estimated, first.ServerMsStatus);
        Assert.Null(first.OutsideDbMs);   // edge case 16
        Assert.Equal(new SkippedCounts(0, 0), list.Skipped);
        Assert.False(list.Truncated);
    }

    [Fact]
    public async Task ListAsync_NothingIsWatched_HasNoRecordsAndDoesNotAskTempo()
    {
        var traces = new FakeTraces(Db(Trace1, "00f067aa0ba902b7", 30, 12.4));

        var list = (await Service(traces, watched: false).ListAsync(null, null, null, CancellationToken.None)).Value;

        Assert.Empty(list.Records);
        Assert.Null(traces.AskedTraceLimit);
    }

    [Fact]
    public async Task ListAsync_InvalidSpanAndUnknownPeer_AreSkippedAndCounted()
    {
        var traces = new FakeTraces(
            Db(Trace1, "00f067aa0ba902b7", 30, 0),                       // edge case 12
            Db(Trace1, "11f067aa0ba902b7", 29, 2, peer: "demo-db"),      // edge case 13
            Db(Trace1, "22f067aa0ba902b7", 28, 2, peer: null),
            Db(Trace1, "33f067aa0ba902b7", 27, 2, peer: "DATABASE"),     // aliases are case-sensitive
            Db(Trace1, "44f067aa0ba902b7", 26, 2, peer: "database"));

        var list = (await Service(traces).ListAsync(null, null, null, CancellationToken.None)).Value;

        Assert.Equal(["44f067aa0ba902b7"], list.Records.Select(r => r.SpanId));
        Assert.Equal(new SkippedCounts(1, 3), list.Skipped);
    }

    [Fact]
    public async Task ListAsync_SpanOutsideTheRange_IsLeftOut()
    {
        var traces = new FakeTraces(Db(Trace1, "00f067aa0ba902b7", 20 * 60, 2), Db(Trace2, "11f067aa0ba902b7", 60, 2));

        var list = (await Service(traces).ListAsync(null, null, null, CancellationToken.None)).Value;

        Assert.Equal(["11f067aa0ba902b7"], list.Records.Select(r => r.SpanId));
    }

    [Fact]
    public async Task ListAsync_MoreRecordsThanLimit_KeepsTheNewestAndSaysTruncated()
    {
        var traces = new FakeTraces(Db(Trace1, "00f067aa0ba902b7", 30, 2), Db(Trace2, "11f067aa0ba902b7", 10, 2));

        var list = (await Service(traces).ListAsync(null, null, 1, CancellationToken.None)).Value;

        Assert.Equal(["11f067aa0ba902b7"], list.Records.Select(r => r.SpanId));
        Assert.True(list.Truncated);
        Assert.Equal(2, traces.AskedTraceLimit);   // limit + 1 traces
    }

    [Fact]
    public async Task ListAsync_NoSpans_IsEmpty()
    {
        var source = new OneMsRtt();

        var list = (await Service(new FakeTraces(), source).ListAsync(null, null, null, CancellationToken.None)).Value;

        Assert.Empty(list.Records);
        Assert.Empty(source.Requests);
    }

    [Theory]
    [InlineData(-10, null)]   // start without end
    [InlineData(-10, -20)]    // end before start
    [InlineData(-61, 0)]      // longer than 60 minutes
    public async Task ListAsync_BadRange_ReturnsInvalidTimeRange(int startMinutes, int? endMinutes)
    {
        var result = await Service(new FakeTraces()).ListAsync(
            Now.AddMinutes(startMinutes), endMinutes is int e ? Now.AddMinutes(e) : null, null, CancellationToken.None);

        Assert.Equal(ErrorCodes.InvalidTimeRange, result.Error.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task ListAsync_BadLimit_ReturnsValidationFailed(int limit)
    {
        var result = await Service(new FakeTraces()).ListAsync(null, null, limit, CancellationToken.None);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
    }

    [Fact]
    public async Task ListAsync_NotSeeded_ReturnsTopologyNotLoaded()
    {
        var result = await Service(new FakeTraces(), seeded: false).ListAsync(null, null, null, CancellationToken.None);

        Assert.Equal(ErrorCodes.TopologyNotLoaded, result.Error.Code);
    }

    [Theory]
    [InlineData("4BF92F3577B34DA6A3CE929D0E0E4736")]
    [InlineData("4bf92f35")]
    [InlineData("not-a-trace")]
    public async Task GetForTraceAsync_MalformedId_ReturnsValidationFailed(string traceId)
    {
        // Edge case 9.
        var result = await Service(new FakeTraces()).GetForTraceAsync(traceId, CancellationToken.None);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
    }

    [Fact]
    public async Task GetForTraceAsync_UnknownTrace_ReturnsUnknownTrace()
    {
        // Edge case 10.
        var result = await Service(new FakeTraces()).GetForTraceAsync(Trace1, CancellationToken.None);

        Assert.Equal(ErrorCodes.UnknownTrace, result.Error.Code);
    }

    [Fact]
    public async Task GetForTraceAsync_TraceWithoutDbSpans_ReturnsEmptyRecords()
    {
        // Edge case 11.
        var result = await Service(new FakeTraces(Server(Trace1, 5))).GetForTraceAsync(Trace1, CancellationToken.None);

        Assert.Equal(Trace1, result.Value.TraceId);
        Assert.Empty(result.Value.Records);
    }

    [Fact]
    public async Task GetForTraceAsync_KnownTrace_ReturnsItsRecords()
    {
        var traces = new FakeTraces(Db(Trace1, "00f067aa0ba902b7", 5, 2), Db(Trace2, "11f067aa0ba902b7", 4, 2));

        var result = await Service(traces).GetForTraceAsync(Trace1, CancellationToken.None);

        Assert.Equal(["00f067aa0ba902b7"], result.Value.Records.Select(r => r.SpanId));
    }
}
