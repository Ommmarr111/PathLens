using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Analysis;
using PathLens.Application.Evidence;
using PathLens.Application.Links;
using PathLens.Application.Options;
using PathLens.Application.Topology;
using PathLens.Application.Traces;
using PathLens.Domain.Engine;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;
using PathLens.Domain.Metrics;
using PathLens.Domain.Traces;
using PathLens.Infrastructure.Evidence;
using PathLens.Infrastructure.Persistence;
using PathLens.Infrastructure.Persistence.Scaffolded;
using PathLens.Infrastructure.Topology;
using Incident = PathLens.Infrastructure.Persistence.Scaffolded.Incident;
using MsOptions = Microsoft.Extensions.Options.Options;


namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// The evidence builder (BE-15) on the real platform database, with fake Prometheus and Tempo readers. Every bundle is
/// written to <c>$PATHLENS_BUNDLE_OUT</c> (or <c>evidence-bundles</c> next to the test assembly); CI runs
/// <c>python3 scripts/ai_contracts.py bundle</c> on each file (Guidelines Phase 2 Addendum §9).
/// </summary>
[Collection(PlatformDatabaseCollection.Name)]
public class EvidenceBuilderTests(PlatformDatabaseFixture database)
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 14, 7, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OpenedAt = new(2027, 2, 10, 14, 5, 42, TimeSpan.Zero);

    private static readonly RuleOptions Rules = RulesFile.LoadFile(Path.Combine(AppContext.BaseDirectory, "config", "rules.json"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Instant readings for the map colours: every value fresh and low.</summary>
    private sealed class QuietInstant : IMetricsReader
    {
        public Task<MetricReadResult> ReadAsync(
            string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken) =>
            Task.FromResult(new MetricReadResult(true, 1, targets.Select(_ => new MetricReading(canonical == "loss_pct" ? 0 : 1000, Now)).ToList()));
    }

    /// <summary>Window readings from a function of (metric, target, is the incident window); records what was asked.</summary>
    private sealed class FakeWindows(Func<string, IReadOnlyDictionary<string, string>, bool, WindowReading> value, params string[] unavailable)
        : IWindowMetricsReader
    {
        public List<(string Canonical, IReadOnlyDictionary<string, string> Target, DateTimeOffset Start, DateTimeOffset End)> Asked { get; } = [];

        public Task<WindowReadResult> ReadWindowAsync(
            string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, DateTimeOffset start, DateTimeOffset end,
            CancellationToken cancellationToken)
        {
            lock (Asked)
            {
                Asked.AddRange(targets.Select(t => (canonical, t, start, end)));
            }

            return Task.FromResult(unavailable.Contains(canonical)
                ? new WindowReadResult(false, targets.Select(_ => WindowReading.None).ToList())
                : new WindowReadResult(true, targets.Select(t => value(canonical, t, end == Now)).ToList()));
        }
    }

    /// <summary>One DB call (checkout → 10.0.6.10) every 2 s in the asked range, lasting <c>ms(incident)</c>; every 10th is an ERROR.</summary>
    private sealed class FakeTraces(Func<bool, double> ms, string peer = "10.0.6.10") : ITraceReader
    {
        public Task<IReadOnlyList<SpanModel>> GetSpansAsync(string service, DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken)
        {
            var incident = end == Now;
            var spans = new List<SpanModel>();
            var n = 0;
            for (var t = start.AddSeconds(1); t < end && n < traceLimit; t = t.AddSeconds(2), n++)
            {
                var startNs = (t - DateTimeOffset.UnixEpoch).Ticks * 100;
                spans.Add(new SpanModel(
                    $"{(incident ? 1 : 2):x2}{n:x30}",
                    $"{n + 1:x16}",
                    "aaaaaaaaaaaaaaaa",
                    SpanKind.Client,
                    startNs,
                    startNs + (long)(ms(incident) * 1_000_000),
                    service,
                    new Dictionary<string, string> { ["db.system.name"] = "postgresql", ["server.address"] = peer },
                    IsError: n % 10 == 9));
            }

            return Task.FromResult<IReadOnlyList<SpanModel>>(spans);
        }

        public Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>B: the statement takes 0.5 ms inside the span and passes the timing checks.</summary>
    private sealed class PgLog : IServerTimeSource
    {
        public ServerMsSource Source => ServerMsSource.PgLog;

        public Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ServerTimeResult>>(requests.Select(r =>
            {
                var start = r.Span.Start.AddTicks(1000);
                var entry = new ServerTimeEntry(r.Span.TraceId, r.Span.SpanId, start, start.AddTicks(5000), 0.5);
                return TimingValidator.Validate(r.Span, [entry], TimeSpan.FromMilliseconds(1));
            }).ToList());
    }

    /// <summary>C with no probe data: every record is source_unavailable.</summary>
    private sealed class EstimatedNoProbes : IServerTimeSource
    {
        public ServerMsSource Source => ServerMsSource.Estimated;

        public Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ServerTimeResult>>(requests.Select(_ => ServerTimeResult.FromEstimate(null)).ToList());
    }

    private PlatformDbContext Context(string? connectionString = null) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connectionString ?? database.SeededConnectionString).Options);

    private EvidenceBuilder Builder(
        PlatformDbContext context, IWindowMetricsReader windows, ITraceReader traceReader, IServerTimeSource serverTime, int maxTraces = 500)
    {
        var repository = new TopologyRepository(context);
        var time = new FixedTime();
        var linkMetrics = new LinkMetricsService(repository, new QuietInstant(), MsOptions.Create(new MetricsOptions()), time);
        var traces = new TraceRecordService(
            traceReader,
            repository,
            serverTime,
            MsOptions.Create(new TempoOptions
            {
                BaseUrl = "http://tempo:3200",
                Attributes = new TempoAttributesOptions { DbSystem = "db.system.name", PeerAddress = "server.address" },
            }),
            MsOptions.Create(new TraceRecordsOptions()),
            time);
        return new EvidenceBuilder(
            repository,
            new IncidentRepository(context),
            new PathFinder(context),
            new TopologyHealthService(linkMetrics, MsOptions.Create(new TopologyHealthOptions())),
            windows,
            traces,
            serverTime,
            MsOptions.Create(new EvidenceOptions { MaxTracesPerWindow = maxTraces }),
            time);
    }

    private static BundleIncident NewIncident(string id) =>
        new(id, OpenedAt, "checkout", new Symptom(SymptomKind.Slow, "DB calls p95 rose from 6.1 ms to 412.9 ms"));

    /// <summary>L3 delay: the L3 probes are 100 ms in the incident window; only checkout and database have containers.</summary>
    internal static WindowReading L3Delay(string canonical, IReadOnlyDictionary<string, string> target, bool incident) => canonical switch
    {
        "latency_ms" when incident && target["src_if"] is "R1:eth1" or "R3:eth0" => new WindowReading(100.4, 102.1, 1),
        "latency_ms" => new WindowReading(0.4, 0.5, 1),
        "loss_pct" => new WindowReading(0, 0, 1),
        "tx_bps" or "rx_bps" => new WindowReading(41_234.5678, 47_000, 1),
        "qdisc_drops" => new WindowReading(0, 0, 1),
        "uptime_success_pct" => new WindowReading(100, 100, 1),
        "uptime_duration_ms" => incident ? new WindowReading(204.8, 209, 1) : new WindowReading(5.1, 9, 1),
        "dns_success_pct" => new WindowReading(100, 100, 1),
        "dns_lookup_ms" => new WindowReading(0.3, 0.4, 1),
        "cpu_pct" when target["name"] is "checkout" or "database" => new WindowReading(1.2, 2.1, 1),
        _ => WindowReading.None,
    };

    /// <summary>Writes the bundle for the CI schema check and returns the parsed JSON.</summary>
    private static async Task<JsonElement> WriteAsync(string name, string json)
    {
        var folder = Environment.GetEnvironmentVariable("PATHLENS_BUNDLE_OUT") is { Length: > 0 } dir
            ? dir
            : Path.Combine(AppContext.BaseDirectory, "evidence-bundles");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, name + ".bundle.json"), json, Ct);
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private static async Task AddIncidentAsync(PlatformDbContext context, string id, int opened = 0, int? resolved = null)
    {
        context.Incident.Add(new Incident
        {
            IncidentId = id,
            AffectedService = "checkout",
            SymptomKind = "slow",
            SymptomDescription = "DB calls p95 rose",
            Status = resolved is null ? "open" : "resolved",
            OpenedAt = OpenedAt.AddSeconds(opened).UtcDateTime,
            ResolvedAt = resolved is { } seconds ? OpenedAt.AddSeconds(seconds).UtcDateTime : null,
            Detector = "static",
            DetectorVersion = "1",
        });
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task L3Delay_BundleHasPathsCandidatesSignalsAndDbCalls_AndIsStored()
    {
        database.RequireDocker();
        await using var context = Context();
        await using var transaction = await context.Database.BeginTransactionAsync(Ct);
        var windows = new FakeWindows(L3Delay, "mem");
        var builder = Builder(context, windows, new FakeTraces(incident => incident ? 200.25 : 2.5), new PgLog());

        var bundle = (await builder.BuildAsync(NewIncident("inc-be15-l3"), Ct)).Value;

        // Windows: incident from opened_at − 15 s to the build time; baseline 300 s ending 30 s before.
        Assert.Equal(new TimeWindow(OpenedAt.AddSeconds(-15), Now), bundle.Windows.Incident);
        Assert.Equal(new TimeWindow(OpenedAt.AddSeconds(-345), OpenedAt.AddSeconds(-45)), bundle.Windows.Baseline);
        Assert.Equal("inc-be15-l3-b1", bundle.BundleId);
        Assert.Equal("v6", bundle.Topology.VersionLabel);

        Assert.Equal([("client", "checkout"), ("checkout", "database")], bundle.Paths.Select(p => (p.From, p.To)));
        Assert.Equal(["L7", "L2", "L5"], bundle.Paths[0].Links);
        Assert.Equal(
            ["link:L2:network", "link:L3:network", "link:L4:network", "link:L5:network", "link:L6:network", "link:L7:network",
             "node:R1:network", "node:R2:network", "node:R3:network",
             "node:checkout:application", "node:database:database", "node:dns:dns"],
            bundle.Candidates.Select(c => $"{c.Kind.ToString().ToLowerInvariant()}:{c.Id}:{c.Layer.ToString().ToLowerInvariant()}"));

        var l3 = bundle.Links.Single(l => l.LinkId == "L3");
        Assert.Equal("R1:eth1", l3.MeasuredAt);
        Assert.Equal(new Signal(0.4, 100.4, 102.1, ValueStatus.Ok), l3.Probes.Single(p => p.SrcIf == "R1:eth1").LatencyMs);
        Assert.Equal(2, l3.Probes.Count);
        Assert.Equal(new Signal(0.412, 0.412, 0.47, ValueStatus.Ok), l3.Utilisation[0].UtilPct);
        Assert.Equal(LinkHealthStatus.Ok, l3.Health.Status);

        var checkout = bundle.Nodes.Single(n => n.NodeId == "checkout");
        Assert.Equal(new Signal(1.2, 1.2, 2.1, ValueStatus.Ok), checkout.CpuPct);
        Assert.Equal(new Signal(1, 1, 1, ValueStatus.Ok), checkout.ContainerUp);
        Assert.Equal(ValueStatus.NotAvailable, checkout.MemBytes.Status);
        Assert.Equal(ValueStatus.NoData, bundle.Nodes.Single(n => n.NodeId == "R1").CpuPct.Status);
        Assert.DoesNotContain(bundle.Nodes, n => n.NodeId == "client");

        // CPU is asked for every alias of every candidate node, as the cAdvisor container name.
        Assert.Contains(windows.Asked, a => a.Canonical == "cpu_pct" && a.Target["name"] == "dnsmasq");

        var db = bundle.DbCalls;
        Assert.Equal(("checkout", "database", ServerMsSource.PgLog), (db.From, db.To, db.ServerMsSource));
        Assert.Equal(46, db.ClientMs.Current.Count);
        Assert.Equal(4, db.ClientMs.Current.ErrorCount);
        Assert.Equal(200.25, db.ClientMs.Current.P50);
        Assert.Equal(2.5, db.ClientMs.Baseline.P95);
        Assert.Equal(46, db.StatusCounts.Measured);
        Assert.Equal(0.5, db.ServerMs.Current.P50);
        Assert.Equal(199.75, db.OutsideDbMs.Current.Max);
        Assert.Equal(DbCalls.MaxSamples, db.Samples.Count);

        Assert.Contains("/nodes/0/cpu_pct", bundle.DataQuality.Missing);
        Assert.DoesNotContain(bundle.DataQuality.Missing, p => p.StartsWith("/service_probes/", StringComparison.Ordinal));
        Assert.Equal(new HttpUptimeEvidence("client", "checkout", new Signal(100, 100, 100, ValueStatus.Ok), new Signal(5.1, 204.8, 209, ValueStatus.Ok)), bundle.ServiceProbes.HttpUptime);
        Assert.Equal(new DnsEvidence("dns", new Signal(100, 100, 100, ValueStatus.Ok), new Signal(0.3, 0.3, 0.4, ValueStatus.Ok)), bundle.ServiceProbes.Dns);
        Assert.Contains(windows.Asked, a => a.Canonical == "dns_lookup_ms" && a.Target["dst"] == "dns");
        Assert.DoesNotContain(bundle.DataQuality.Missing, p => p.StartsWith("/links/", StringComparison.Ordinal));
        Assert.Contains(bundle.DataQuality.Notes, n => n.Contains("R1, R2, R3, dns", StringComparison.Ordinal));

        // Stored with its incident; the body is the JSON text.
        await AddIncidentAsync(context, "inc-be15-l3");
        var body = await new EvidenceRepository(context).SaveAsync(bundle, Ct);
        var json = await WriteAsync("be15-l3-delay", body);
        Assert.Equal("1.0", json.GetProperty("schema_version").GetString());
        Assert.Equal("2027-02-10T14:07:00Z", json.GetProperty("created_at").GetString());
        Assert.Equal("measured", json.GetProperty("db_calls").GetProperty("samples")[0].GetProperty("server_ms_status").GetString());

        var stored = await context.EvidenceBundle.AsNoTracking().SingleAsync(b => b.IncidentId == "inc-be15-l3", Ct);
        Assert.Equal("inc-be15-l3-b1", stored.BundleId);
        Assert.Equal(
            JsonDocument.Parse(stored.Body).RootElement.GetProperty("links").GetArrayLength(),
            json.GetProperty("links").GetArrayLength());
        // BE-17: the stored bundle reads back, the rule engine runs on it, and the answer is stored (real tables).
        var lookup = await new EvidenceRepository(context).FindByIncidentAsync("inc-be15-l3", Ct);
        Assert.True(lookup.IncidentExists);
        Assert.Equal(bundle.Links.Count, lookup.Bundle!.Links.Count);
        Assert.False((await new EvidenceRepository(context).FindByIncidentAsync("inc-none", Ct)).IncidentExists);

        var service = new AnalysisService(
            new EvidenceRepository(context),
            new AnalysisRepository(context, new FixedTime()),
            new FakeAi(),
            Rules,
            new FixedTime());
        var first = (await service.RunAsync("inc-be15-l3", "rules", Ct)).Value;
        var second = (await service.RunAsync("inc-be15-l3", "rules", Ct)).Value;

        Assert.Equal(("inc-be15-l3-rules-1", "inc-be15-l3-rules-2"), (first.AnalysisId, second.AnalysisId));
        var result = JsonDocument.Parse(first.ResultJson!).RootElement;
        Assert.Equal("L3", result.GetProperty("suspects")[0].GetProperty("id").GetString());
        await WriteResultAsync("be15-l3-delay", first.ResultJson!);

        var row = await context.Analysis.AsNoTracking().SingleAsync(a => a.AnalysisId == "inc-be15-l3-rules-1", Ct);
        Assert.Equal(("rules", "pathlens-rules", "0.3.1", true, "ok", "network"), (row.AnalyzerKind, row.AnalyzerName, row.AnalyzerVersion, row.Valid, row.Status, row.Layer));
        Assert.Null(row.Model);
        Assert.Equal("inc-be15-l3-b1", row.BundleId);

        // An AI answer of any shape can be stored (P2 Baseline §4.6: every answer is kept).
        var text = (await service.RunAsync("inc-be15-l3", "ai", Ct)).Value;
        var wrong = (await service.RunAsync("inc-be15-l3", "ai", Ct)).Value;
        Assert.Equal(("inc-be15-l3-ai-1", "inc-be15-l3-ai-2"), (text.AnalysisId, wrong.AnalysisId));
        var listed = await new AnalysisRepository(context, new FixedTime()).ListAsync("inc-be15-l3", Ct);
        Assert.Equal(["I think it is L3", null], listed.Where(a => a.AnalyzerKind == PathLens.Domain.Analysis.AnalyzerKind.Ai).Select(a => a.RawOutput));
        Assert.All(listed.Where(a => a.AnalyzerKind == PathLens.Domain.Analysis.AnalyzerKind.Ai), a => Assert.Equal((false, "wrong"), (a.Valid, a.Errors.Single())));
        Assert.Equal("fake-model-1", (await context.Analysis.AsNoTracking().SingleAsync(a => a.AnalysisId == "inc-be15-l3-ai-2", Ct)).Model);
    }

    /// <summary>First an answer that is no JSON, then a result that breaks the schema.</summary>
    private sealed class FakeAi : IAiAnalyzer
    {
        private readonly Queue<AiAnswer> _answers = new(
        [
            new AiAnswer(false, ["wrong"], null, "I think it is L3"),
            new AiAnswer(false, ["wrong"], """
                {"status":"sure","layer":"L3","analyzer":{"kind":"ai","name":"pathlens-ai","version":"prompt-v1","model":"fake-model-1"},
                 "produced_at":"2027-02-10T14:07:09.123Z","duration_ms":12.5}
                """, null),
        ]);

        public Task<AiAnswer> AnalyzeAsync(PathLens.Domain.Evidence.EvidenceBundle bundle, CancellationToken cancellationToken) => Task.FromResult(_answers.Dequeue());
    }

    private static async Task WriteResultAsync(string name, string json)
    {
        var folder = Environment.GetEnvironmentVariable("PATHLENS_BUNDLE_OUT") is { Length: > 0 } dir
            ? dir
            : Path.Combine(AppContext.BaseDirectory, "evidence-bundles");
        await File.WriteAllTextAsync(Path.Combine(folder, name + ".result.json"), json, Ct);
    }

    [Fact]
    public async Task NoMetricsNoProbes_EverySignalIsInDataQuality()
    {
        database.RequireDocker();
        await using var context = Context();
        var builder = Builder(context, new FakeWindows((_, _, _) => WindowReading.None, "mem", "qdisc_drops"), new FakeTraces(_ => 3), new EstimatedNoProbes(), maxTraces: 10);

        var bundle = (await builder.BuildAsync(NewIncident("inc-be15-empty"), Ct)).Value;

        Assert.All(bundle.Links.SelectMany(l => l.Probes), p => Assert.Equal(ValueStatus.NoData, p.LossPct.Status));
        Assert.All(bundle.Links, l => Assert.Equal(ValueStatus.NotAvailable, l.QdiscDropsPerS.Status));
        Assert.All(bundle.Nodes, n => Assert.Equal(ValueStatus.NoData, n.ContainerUp.Status));
        Assert.Equal(10, bundle.DbCalls.StatusCounts.SourceUnavailable);
        Assert.Equal(0, bundle.DbCalls.ServerMs.Current.Count);
        Assert.Null(bundle.DbCalls.OutsideDbMs.Current.P50);
        Assert.Contains(bundle.DataQuality.Notes, n => n.StartsWith("Only 10 traces of the baseline window", StringComparison.Ordinal));
        Assert.Contains(bundle.DataQuality.Notes, n => n.Contains("qdisc_drops", StringComparison.Ordinal));
        Assert.Contains("The HTTP uptime probe has no samples in the baseline or the incident window.", bundle.DataQuality.Notes);
        Assert.Equal(ValueStatus.NoData, bundle.ServiceProbes.Dns.LookupMs.Status);

        var signals = bundle.Links.Sum(l => l.Utilisation.Count + 2 * l.Probes.Count + 1) + 3 * bundle.Nodes.Count + 4;
        Assert.Equal(signals, bundle.DataQuality.Missing.Count);

        await WriteAsync("be15-no-data", Infrastructure.Evidence.EvidenceJson.Serialize(bundle));
    }

    /// <summary>
    /// The same link cut twice in a few minutes: with the first cut in the baseline, the second one looked normal and the
    /// engine named nobody (D-093). Times are seconds from <c>opened_at</c>; the usual window is -345 to -45.
    /// </summary>
    [Theory]
    [InlineData(-900, -400, -345, -45)]     // over long enough: nothing changes
    [InlineData(-400, -200, -170, -45)]     // the time since then is enough
    [InlineData(-300, -90, -645, -345)]     // too little time since then: before it
    public async Task EarlierIncident_IsNotInTheBaseline(int opened, int resolved, int start, int end)
    {
        database.RequireDocker();
        await using var context = Context();
        await using var transaction = await context.Database.BeginTransactionAsync(Ct);
        await AddIncidentAsync(context, "inc-earlier", opened, resolved);
        await AddIncidentAsync(context, "inc-now");
        var windows = new FakeWindows(L3Delay, "mem");

        var bundle = (await Builder(context, windows, new FakeTraces(_ => 2.5), new PgLog()).BuildAsync(NewIncident("inc-now"), Ct)).Value;

        var expected = new TimeWindow(OpenedAt.AddSeconds(start), OpenedAt.AddSeconds(end));
        Assert.Equal(expected, bundle.Windows.Baseline);
        Assert.Equal([expected.End, Now], windows.Asked.Where(a => a.Canonical == "loss_pct").Select(a => a.End).Distinct().Order());
        Assert.Equal(end != -45 || start != -345, bundle.DataQuality.Notes.Any(n => n.StartsWith("An earlier incident is close", StringComparison.Ordinal)));
        await WriteAsync($"earlier-incident{resolved}", Infrastructure.Evidence.EvidenceJson.Serialize(bundle));
    }

    [Fact]
    public async Task EarlierIncident_AndNothingMeasuredBeforeIt_TheUsualBaselineWithANote()
    {
        database.RequireDocker();
        await using var context = Context();
        await using var transaction = await context.Database.BeginTransactionAsync(Ct);
        await AddIncidentAsync(context, "inc-earlier", -300, -90);
        var windows = new FakeWindows((canonical, target, incident) => incident ? L3Delay(canonical, target, incident) : WindowReading.None, "mem");

        var bundle = (await Builder(context, windows, new FakeTraces(_ => 2.5), new PgLog()).BuildAsync(NewIncident("inc-now"), Ct)).Value;

        Assert.Equal(new TimeWindow(OpenedAt.AddSeconds(-345), OpenedAt.AddSeconds(-45)), bundle.Windows.Baseline);
        Assert.Contains(bundle.DataQuality.Notes, n => n.StartsWith("The baseline window touches an earlier incident", StringComparison.Ordinal));
    }

    /// <summary>
    /// A network with other names, where the service's name is not its node's name, and with a link (L9) that only DNS
    /// lookups cross. It is evidence as well, or a fault there could never be named (D-091).
    /// </summary>
    [Theory]
    [InlineData("L9", "farm:p6", "far:p1", "dns_lookup_ms")]
    [InlineData("L1", "edge:ge-0.0.0", "", "uptime_duration_ms")]
    public async Task OtherNetwork_EvidenceFollowsItsMonitoring_AndTheEngineNamesTheSlowLink(string link, string aEnd, string bEnd, string slowProbe)
    {
        var connection = await database.CreateDatabaseAsync($"evidence_shop_{link.ToLowerInvariant()}");
        await using var context = Context(connection);
        await LoadShopAsync(context, file => file);
        var windows = new FakeWindows((canonical, target, incident) => canonical switch
        {
            "latency_ms" when incident && (target["src_if"] == aEnd || target["src_if"] == bEnd) => new WindowReading(100.4, 102.1, 1),
            _ when incident && canonical == slowProbe => new WindowReading(204.8, 209, 1),
            "uptime_duration_ms" => new WindowReading(5.1, 9, 1),
            _ => L3Delay(canonical, target, incident: false),
        }, "mem");

        var bundle = (await Builder(context, windows, new FakeTraces(_ => 2.5, "172.16.8.10"), new PgLog())
            .BuildAsync(NewIncident($"inc-shop-{link}") with { AffectedService = "shop" }, Ct)).Value;

        Assert.Equal([("desk", "web1"), ("web1", "sql1")], bundle.Paths.Select(p => (p.From, p.To)));
        // Not in it: core2 with L3 and L5, and the second cable L40, which no traffic of the service crosses.
        Assert.Equal(
            ["L1:network", "L2:network", "L4:network", "L6:network", "L7:network", "L8:network", "L9:network", "L10:network",
             "core1:network", "edge:network", "far:network", "farm:network", "store:network", "ns1:dns", "sql1:database", "web1:application"],
            bundle.Candidates.Select(c => $"{c.Id}:{c.Layer.ToString().ToLowerInvariant()}"));
        Assert.Equal(("web1", "sql1"), (bundle.DbCalls.From, bundle.DbCalls.To));
        Assert.Equal(46, bundle.DbCalls.ClientMs.Current.Count);
        Assert.Equal(("desk", "shop", "ns1"), (bundle.ServiceProbes.HttpUptime.Source, bundle.ServiceProbes.HttpUptime.Target, bundle.ServiceProbes.Dns.Target));
        Assert.Contains(windows.Asked, a => a.Canonical == "cpu_pct" && a.Target["name"] == "shop-container");

        var result = RuleEngine.Analyze(bundle, Rules, Now);
        Assert.Equal(link, result.Suspects[0].Id);
        await WriteAsync($"any-network-{link}", Infrastructure.Evidence.EvidenceJson.Serialize(bundle));
        await WriteResultAsync($"any-network-{link}", Infrastructure.Evidence.EvidenceJson.Serialize(result));
    }

    [Fact]
    public async Task NetworkWithoutDatabaseAndDns_HasOnePath_AndNoDnsProbe()
    {
        await using var context = Context(await database.CreateDatabaseAsync("evidence_small"));
        await LoadShopAsync(context, file => file.Replace("  database: sql1\n", "").Replace("  dns: ns1\n", ""));
        var windows = new FakeWindows(L3Delay, "mem");

        var bundle = (await Builder(context, windows, new FakeTraces(_ => 2.5), new PgLog())
            .BuildAsync(NewIncident("inc-shop-small") with { AffectedService = "shop" }, Ct)).Value;

        Assert.Equal([("desk", "web1")], bundle.Paths.Select(p => (p.From, p.To)));
        Assert.Equal(["L1", "L2", "L4", "L6"], bundle.Links.Select(l => l.LinkId));
        Assert.Equal(new DnsEvidence("none", Signal.NotAvailable, Signal.NotAvailable), bundle.ServiceProbes.Dns);
        Assert.DoesNotContain(windows.Asked, a => a.Canonical.StartsWith("dns_", StringComparison.Ordinal));
        Assert.Contains("The topology names no dns node, so there is no DNS probe.", bundle.DataQuality.Notes);
        Assert.Equal(0, bundle.DbCalls.ClientMs.Current.Count);
        await WriteAsync("any-network-small", Infrastructure.Evidence.EvidenceJson.Serialize(bundle));
    }

    [Fact]
    public async Task IncidentOfAnotherService_ValidationFailed()
    {
        database.RequireDocker();
        await using var context = Context();
        var builder = Builder(context, new FakeWindows(L3Delay), new FakeTraces(_ => 3), new PgLog());

        var result = await builder.BuildAsync(NewIncident("inc-shop") with { AffectedService = "shop" }, Ct);

        Assert.Equal(["'shop' is not the watched service of the topology"], result.Error.Errors!["affected_service"]);
    }

    private static async Task LoadShopAsync(PlatformDbContext context, Func<string, string> change)
    {
        var file = change(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "topology", "shop.yaml"), Ct));
        var import = new TopologyImportService(
            new YamlTopologyFileReader(), new TopologyStore(context), NullLogger<TopologyImportService>.Instance);
        Assert.True((await import.ImportAsync(file, Ct)).IsSuccess);
    }

    [Fact]
    public async Task OpenedAfterBuildTime_ValidationFailed()
    {
        database.RequireDocker();
        await using var context = Context();
        var builder = Builder(context, new FakeWindows(L3Delay), new FakeTraces(_ => 3), new PgLog());

        var result = await builder.BuildAsync(NewIncident("inc-late") with { OpenedAt = Now.AddSeconds(30) }, Ct);

        Assert.Equal(ErrorCodes.ValidationFailed, result.Error.Code);
    }

    [Fact]
    public async Task UnseededTopology_TopologyNotLoaded()
    {
        database.RequireDocker();
        await using var context = Context(database.UnseededConnectionString);
        var builder = Builder(context, new FakeWindows(L3Delay), new FakeTraces(_ => 3), new PgLog());

        var result = await builder.BuildAsync(NewIncident("inc-unseeded"), Ct);

        Assert.Equal(ErrorCodes.TopologyNotLoaded, result.Error.Code);
    }

    [Fact]
    public async Task SecondBundleForSameIncident_Rejected()
    {
        database.RequireDocker();
        await using var context = Context();
        await using var transaction = await context.Database.BeginTransactionAsync(Ct);
        var builder = Builder(context, new FakeWindows(L3Delay, "mem"), new FakeTraces(_ => 3), new PgLog());
        var bundle = (await builder.BuildAsync(NewIncident("inc-be15-twice"), Ct)).Value;
        await AddIncidentAsync(context, "inc-be15-twice");
        var repository = new EvidenceRepository(context);
        await repository.SaveAsync(bundle, Ct);
        context.ChangeTracker.Clear();

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveAsync(bundle with { BundleId = "inc-be15-twice-b2" }, Ct));

        Assert.Equal("23505", Assert.IsType<Npgsql.PostgresException>(error.InnerException).SqlState);
    }
}
