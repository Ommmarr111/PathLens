using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;
using PathLens.Application.Common;
using PathLens.Application.Incidents;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Persistence.Scaffolded;
using PathLens.IntegrationTests.Support;
using Incident = PathLens.Domain.Incidents.Incident;

namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// BE-12 on the real platform database: a fault in the probe series opens one incident, its bundle and rule analysis are
/// stored, the incident resolves, and the <c>/api/incidents</c> endpoints show it. Prometheus and Tempo are fakes; the
/// test moves the clock and runs the cycles itself.
/// </summary>
[Collection(PlatformDatabaseCollection.Name)]
public sealed class IncidentFlowTests(PlatformDatabaseFixture database) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The fault starts here, ten minutes ago: the calls through the API then use the real time (JWT lifetime).</summary>
    private readonly DateTimeOffset _faultStart = new DateTimeOffset(
        DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute, TimeSpan.Zero).AddMinutes(-10);

    private sealed class MovableTime : TimeProvider
    {
        public DateTimeOffset? Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now ?? base.GetUtcNow();
    }

    /// <summary>A probe every second: 205 ms during the 90 s fault, else 5 ms.</summary>
    private sealed class FakeProbe(DateTimeOffset faultStart) : IProbeReader
    {
        public Task<IReadOnlyList<ProbeSample>> ReadAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
        {
            var samples = new List<ProbeSample>();
            for (var t = start.AddSeconds(1); t <= end; t = t.AddSeconds(1))
            {
                samples.Add(new ProbeSample(t, true, 200, t > faultStart && t <= faultStart.AddSeconds(90) ? 205 : 5));
            }

            return Task.FromResult<IReadOnlyList<ProbeSample>>(samples);
        }

        /// <summary>One probe a second for checkout, 1 in 8 failed; no other service has a probe.</summary>
        public Task<UptimeReading> ReadUptimeAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) =>
            Task.FromResult(service == "checkout" ? new UptimeReading(87.5, (long)(end - start).TotalSeconds) : new UptimeReading(null, 0));
    }

    private sealed class QuietMetrics(TimeProvider time) : IMetricsReader
    {
        public Task<MetricReadResult> ReadAsync(
            string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken) =>
            Task.FromResult(new MetricReadResult(true, 1, targets.Select(_ => new MetricReading(canonical == "loss_pct" ? 0 : 1000, time.GetUtcNow())).ToList()));
    }

    private sealed class L3DelayWindows(TimeProvider time) : IWindowMetricsReader
    {
        public Task<WindowReadResult> ReadWindowAsync(
            string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, DateTimeOffset start, DateTimeOffset end,
            CancellationToken cancellationToken) =>
            Task.FromResult(new WindowReadResult(
                canonical != "mem", targets.Select(t => EvidenceBuilderTests.L3Delay(canonical, t, end == time.GetUtcNow())).ToList()));
    }

    private sealed class NoTraces : ITraceReader
    {
        public Task<IReadOnlyList<SpanModel>> GetSpansAsync(string service, DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpanModel>>([]);

        public Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>Gives the next reply on every question, and notes when it was asked: an answer, or "no answer" for <c>null</c>.</summary>
    private sealed class FakeAi(TimeProvider time) : IAiAnalyzer
    {
        public Queue<AiAnswer?> Replies { get; } = new();

        public List<(DateTimeOffset At, string IncidentId)> Asked { get; } = [];

        public Task<AiAnswer> AnalyzeAsync(Domain.Evidence.EvidenceBundle bundle, CancellationToken cancellationToken)
        {
            Asked.Add((time.GetUtcNow(), bundle.Incident.IncidentId));
            return Replies.TryDequeue(out var reply) && reply is not null
                ? Task.FromResult(reply)
                : throw new UpstreamUnavailableException("AI Analysis Service", "model_unavailable");
        }
    }

    private readonly MovableTime _time = new();
    private FakeAi? _fakeAi;
    private WebApplicationFactory<Program>? _app;

    private FakeAi Ai => _fakeAi ??= new FakeAi(_time);

    private WebApplicationFactory<Program> App => _app ??= new PathLensApiFactory().WithWebHostBuilder(builder => builder
        .UseSetting("ConnectionStrings:Platform", database.SeededConnectionString)
        .UseSetting("Detection:SlowMs", "50")
        .UseSetting("Analysis:AutoAnalyzers", "rules,ai")
        .UseSetting("AiService:BaseUrl", "http://ai.test")
        .ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_time);
            services.RemoveAll<IProbeReader>();
            services.AddSingleton<IProbeReader>(new FakeProbe(_faultStart));
            services.RemoveAll<IMetricsReader>();
            services.AddSingleton<IMetricsReader, QuietMetrics>();
            services.RemoveAll<IWindowMetricsReader>();
            services.AddSingleton<IWindowMetricsReader, L3DelayWindows>();
            services.RemoveAll<ITraceReader>();
            services.AddSingleton<ITraceReader, NoTraces>();
            services.RemoveAll<IAiAnalyzer>();
            services.AddSingleton<IAiAnalyzer>(Ai);
        }));

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>The other tests of this database expect no incident rows.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_app is null)
        {
            return;
        }

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await db.Analysis.ExecuteDeleteAsync(CancellationToken.None);
            await db.EvidenceBundle.ExecuteDeleteAsync(CancellationToken.None);
            await db.Incident.ExecuteDeleteAsync(CancellationToken.None);
        }

        await _app.DisposeAsync();
    }

    private async Task<T> CycleAsync<TService, T>(Func<TService, Task<T>> run)
        where TService : notnull
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> GetAsync(string path, bool login = true)
    {
        using var client = App.CreateClient();
        if (login)
        {
            await CycleAsync<UserSeeder, bool>(async s =>
            {
                await s.SeedIfEmptyAsync(Ct);
                return true;
            });
            using var answer = await client.PostAsJsonAsync(
                "/api/auth/login", new { username = PathLensApiFactory.ViewerUsername, password = PathLensApiFactory.ViewerPassword }, Ct);
            var token = JsonElement.Parse(await answer.Content.ReadAsStringAsync(Ct)).GetProperty("access_token").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await client.GetAsync(path, Ct);
        return (response.StatusCode, JsonElement.Parse(await response.Content.ReadAsStringAsync(Ct)));
    }

    [Fact]
    public async Task Fault_OpensOneIncident_StoresEvidenceAndAnalysis_Resolves_AndIsShown()
    {
        database.RequireDocker();
        var decisions = new List<(int Second, string Decision)>();
        var bundles = new List<(int Second, string IncidentId)>();
        for (var second = -30; second <= 240; second += 5)
        {
            _time.Now = _faultStart.AddSeconds(second);
            var decision = await CycleAsync<DetectionService, IncidentDecision>(s => s.RunCycleAsync(Ct));
            if (decision is not IncidentDecision.None)
            {
                decisions.Add((second, decision.GetType().Name));
            }

            bundles.AddRange((await CycleAsync<IncidentAnalysisService, IReadOnlyList<string>>(s => s.RunCycleAsync(Ct))).Select(id => (second, id)));
        }

        // A cycle at t judges the window that ends at t − 5 s (2 s ingest delay, then down to a multiple of 5 s).
        Assert.Equal([(15, "Open"), (165, "Resolve")], decisions);
        var openedAt = _faultStart.AddSeconds(5);
        var id = $"inc-{openedAt:yyyyMMdd'T'HHmmss'Z'}";
        Assert.Equal([(65, id)], bundles);

        _time.Now = null;
        var (status, list) = await GetAsync("/api/incidents");
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(list.GetProperty("truncated").GetBoolean());
        var incident = Assert.Single(list.GetProperty("incidents").EnumerateArray());
        Assert.Equal(
            ["incident_id", "affected_service", "symptom", "status", "opened_at", "resolved_at", "duration_s", "detector", "top_suspect"],
            incident.EnumerateObject().Select(p => p.Name));
        Assert.Equal(id, incident.GetProperty("incident_id").GetString());
        Assert.Equal("slow", incident.GetProperty("symptom").GetProperty("kind").GetString());
        Assert.Equal("resolved", incident.GetProperty("status").GetString());
        Assert.Equal(95, incident.GetProperty("duration_s").GetDouble());
        Assert.Equal("static", incident.GetProperty("detector").GetProperty("name").GetString());
        Assert.Equal("L3", incident.GetProperty("top_suspect").GetProperty("id").GetString());
        Assert.Equal("link", incident.GetProperty("top_suspect").GetProperty("kind").GetString());
        Assert.Equal("rules", incident.GetProperty("top_suspect").GetProperty("analyzer_kind").GetString());

        Assert.Empty((await GetAsync("/api/incidents?status=open")).Body.GetProperty("incidents").EnumerateArray());
        Assert.Single((await GetAsync("/api/incidents?status=resolved&limit=1")).Body.GetProperty("incidents").EnumerateArray());

        var (_, detail) = await GetAsync($"/api/incidents/{id}");
        Assert.Equal(id, detail.GetProperty("incident_id").GetString());
        Assert.True(detail.GetProperty("evidence_ready").GetBoolean());
        Assert.Equal($"{id}-rules-1", detail.GetProperty("latest_analyses").GetProperty("rules").GetProperty("analysis_id").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("latest_analyses").GetProperty("ai").ValueKind);

        var (_, evidence) = await GetAsync($"/api/incidents/{id}/evidence");
        Assert.Equal($"{id}-b1", evidence.GetProperty("bundle_id").GetString());
        Assert.Equal(204.8, evidence.GetProperty("service_probes").GetProperty("http_uptime").GetProperty("duration_ms").GetProperty("current").GetDouble());

        var analysis = Assert.Single((await GetAsync($"/api/incidents/{id}/analyses")).Body.GetProperty("analyses").EnumerateArray());
        Assert.True(analysis.GetProperty("valid").GetBoolean());
        Assert.Equal("L3", analysis.GetProperty("result").GetProperty("suspects")[0].GetProperty("id").GetString());

        var (_, mttr) = await GetAsync("/api/mttr");
        Assert.Equal((95, 1, 0), (mttr.GetProperty("mttr_s").GetDouble(), mttr.GetProperty("incident_count").GetInt32(), mttr.GetProperty("open_count").GetInt32()));
    }

    /// <summary>
    /// D-082: the cycle that builds bundles never asks the AI, and an AI without an answer is asked again after 1, 2 and
    /// 4 minutes. A wrong answer is stored and never asked for again.
    /// </summary>
    [Fact]
    public async Task Ai_IsAskedApart_AgainWhenBusy_AndOnlyUntilItAnswers()
    {
        database.RequireDocker();
        var start = _faultStart;
        async Task IncidentAsync(string id)
        {
            var incident = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), start) with { IncidentId = id };
            Assert.True(await CycleAsync<IIncidentRepository, bool>(r => r.OpenAsync(incident, Ct)));
            Assert.True(await CycleAsync<IIncidentRepository, bool>(r => r.ResolveAsync(id, start.AddSeconds(30), Ct)));
        }

        async Task<List<(int Second, string Id)>> AskedAsync(int fromSecond, int toSecond)
        {
            Ai.Asked.Clear();
            for (var second = fromSecond; second <= toSecond; second += 5)
            {
                _time.Now = start.AddSeconds(second);
                await CycleAsync<AiAnalysisService, bool>(async s =>
                {
                    await s.RunCycleAsync(Ct);
                    return true;
                });
            }

            return Ai.Asked.Select(a => ((int)(a.At - start).TotalSeconds, a.IncidentId)).ToList();
        }

        Task<IReadOnlyList<StoredAnalysis>> Stored(string id) =>
            CycleAsync<IAnalysisRepository, IReadOnlyList<StoredAnalysis>>(r => r.ListAsync(id, Ct));

        // Two bundles in one cycle, with their rules answers and without a question to the AI.
        await IncidentAsync("inc-a");
        await IncidentAsync("inc-b");
        _time.Now = start.AddSeconds(60);
        Assert.Equal(["inc-a", "inc-b"], (await CycleAsync<IncidentAnalysisService, IReadOnlyList<string>>(s => s.RunCycleAsync(Ct))).Order());
        Assert.Empty(Ai.Asked);
        Assert.Equal(Domain.Analysis.AnalyzerKind.Rules, Assert.Single(await Stored("inc-a")).AnalyzerKind);

        // a gets no answer, b a wrong one; a minute later a gets one.
        Ai.Replies.Enqueue(null);
        Ai.Replies.Enqueue(new AiAnswer(false, ["answer: not a JSON object"], null, "It is L3"));
        Ai.Replies.Enqueue(new AiAnswer(false, ["answer: not a JSON object"], null, "It is L2"));
        Assert.Equal([(65, "inc-a"), (65, "inc-b"), (125, "inc-a")], await AskedAsync(65, 1000));
        Assert.Equal("It is L2", Assert.Single(await Stored("inc-a"), a => a.AnalyzerKind == Domain.Analysis.AnalyzerKind.Ai).RawOutput);
        Assert.Equal("It is L3", Assert.Single(await Stored("inc-b"), a => a.AnalyzerKind == Domain.Analysis.AnalyzerKind.Ai).RawOutput);

        // Never an answer: four questions, then no more.
        start = start.AddSeconds(2000);
        await IncidentAsync("inc-c");
        _time.Now = start.AddSeconds(30);
        Assert.Equal(["inc-c"], await CycleAsync<IncidentAnalysisService, IReadOnlyList<string>>(s => s.RunCycleAsync(Ct)));
        Assert.Equal([(30, "inc-c"), (90, "inc-c"), (210, "inc-c"), (450, "inc-c")], await AskedAsync(30, 1200));

        // A bundle older than the limit is not asked about, also when nothing is remembered.
        App.Services.GetRequiredService<AiRetries>().Keep([]);
        Assert.Equal([], await AskedAsync(935, 940));
    }

    /// <summary>
    /// BE-13 "Done when": MTTR equals the hand calculation. Resolved in 12:00 to 13:00: 60 s, 90 s and 101 s, so
    /// (60 + 90 + 101) / 3 = 83.667 s. One is resolved before the range, one after it (open at 13:00), one never.
    /// </summary>
    [Fact]
    public async Task Mttr_EqualsTheHandCalculation()
    {
        database.RequireDocker();
        var noon = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
        async Task Add(int openSecond, int? resolvedSecond)
        {
            var incident = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), noon.AddSeconds(openSecond));
            Assert.True(await CycleAsync<IIncidentRepository, bool>(r => r.OpenAsync(incident, Ct)));
            if (resolvedSecond is { } second)
            {
                Assert.True(await CycleAsync<IIncidentRepository, bool>(r => r.ResolveAsync(incident.IncidentId, noon.AddSeconds(second), Ct)));
            }
        }

        await Add(-600, -1);
        await Add(-30, 30);
        await Add(600, 690);
        await Add(1000, 1101);
        await Add(3590, 3700);
        await Add(7200, null);

        var (status, body) = await GetAsync("/api/mttr?service=checkout&start=2026-03-01T12:00:00Z&end=2026-03-01T13:00:00Z");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["service", "start", "end", "mttr_s", "incident_count", "open_count"], body.EnumerateObject().Select(p => p.Name));
        Assert.Equal(83.667, body.GetProperty("mttr_s").GetDouble());
        Assert.Equal((3, 1), (body.GetProperty("incident_count").GetInt32(), body.GetProperty("open_count").GetInt32()));

        var (_, none) = await GetAsync("/api/mttr?start=2026-02-01T00:00:00Z&end=2026-02-02T00:00:00Z");
        Assert.Equal((JsonValueKind.Null, 0), (none.GetProperty("mttr_s").ValueKind, none.GetProperty("incident_count").GetInt32()));
    }

    [Fact]
    public async Task Uptime_DefaultsToCheckoutAndTheLastDay()
    {
        database.RequireDocker();

        var (status, body) = await GetAsync("/api/uptime");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(["service", "start", "end", "uptime_pct", "probe_samples", "status"], body.EnumerateObject().Select(p => p.Name));
        Assert.Equal(("checkout", 87.5, 86400, "ok"), (
            body.GetProperty("service").GetString(), body.GetProperty("uptime_pct").GetDouble(),
            body.GetProperty("probe_samples").GetInt32(), body.GetProperty("status").GetString()));

        var (_, other) = await GetAsync("/api/uptime?service=database");
        Assert.Equal((JsonValueKind.Null, 0, "no_data"), (
            other.GetProperty("uptime_pct").ValueKind, other.GetProperty("probe_samples").GetInt32(), other.GetProperty("status").GetString()));
    }

    /// <summary>The repository's own guards: one open incident per service, a frozen symptom once there is evidence, one resolve.</summary>
    [Fact]
    public async Task Repository_GuardsEveryChange()
    {
        database.RequireDocker();
        var opened = _faultStart;
        var incident = Incident.Open("checkout", new Symptom(SymptomKind.Errors, "50 %"), opened);

        async Task<T> Call<T>(Func<IIncidentRepository, Task<T>> run) => await CycleAsync(run);

        Assert.Null(await Call(r => r.FindOpenAsync("checkout", Ct)));
        Assert.True(await Call(r => r.OpenAsync(incident, Ct)));
        Assert.False(await Call(r => r.OpenAsync(incident with { IncidentId = "inc-second" }, Ct)));
        Assert.Equal(incident, await Call(r => r.FindOpenAsync("checkout", Ct)));

        Assert.True(await Call(r => r.ChangeSymptomAsync(incident.IncidentId, new Symptom(SymptomKind.Unavailable, "none"), Ct)));
        Assert.Equal(SymptomKind.Unavailable, Assert.Single(await Call(r => r.ListWithoutEvidenceAsync(opened, Ct))).Symptom.Kind);
        Assert.Empty(await Call(r => r.ListWithoutEvidenceAsync(opened.AddSeconds(1), Ct)));

        await using (var scope = App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.EvidenceBundle.Add(new Infrastructure.Persistence.Scaffolded.EvidenceBundle
            {
                BundleId = "b1", IncidentId = incident.IncidentId, CreatedAt = opened.UtcDateTime, Body = "{}",
            });
            await db.SaveChangesAsync(Ct);
        }

        Assert.False(await Call(r => r.ChangeSymptomAsync(incident.IncidentId, new Symptom(SymptomKind.Slow, "x"), Ct)));
        Assert.Empty(await Call(r => r.ListWithoutEvidenceAsync(opened, Ct)));
        Assert.True(await Call(r => r.ResolveAsync(incident.IncidentId, opened.AddSeconds(30), Ct)));
        Assert.False(await Call(r => r.ResolveAsync(incident.IncidentId, opened.AddSeconds(40), Ct)));
        var found = await Call(r => r.FindAsync(incident.IncidentId, Ct));
        Assert.Equal((opened.AddSeconds(30), true), (found!.Incident.ResolvedAt, found.EvidenceReady));
        Assert.Null(found.TopSuspect);

        // The incidents that a baseline window has to avoid (D-093): opened before, and open at that time or later.
        Task<IReadOnlyList<Incident>> Earlier(int openFrom, int openedBefore, string service = "checkout") =>
            Call(r => r.ListEarlierAsync(service, opened.AddSeconds(openFrom), opened.AddSeconds(openedBefore), Ct));
        Assert.Equal(incident.IncidentId, Assert.Single(await Earlier(30, 1)).IncidentId);
        Assert.Empty(await Earlier(31, 1));
        Assert.Empty(await Earlier(-60, 0));
        Assert.Empty(await Earlier(30, 1, "database"));
    }

    [Theory]
    [InlineData("/api/incidents?status=closed", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/incidents?limit=0", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/incidents?start=2027-02-10T00:00:00Z", HttpStatusCode.BadRequest, "invalid_time_range")]
    [InlineData("/api/uptime?service=nope", HttpStatusCode.NotFound, "unknown_node")]
    [InlineData("/api/uptime?start=2027-02-01T00:00:00Z&end=2027-02-08T00:00:01Z", HttpStatusCode.BadRequest, "invalid_time_range")]
    [InlineData("/api/mttr?start=2027-02-02T00:00:00Z&end=2027-02-01T00:00:00Z", HttpStatusCode.BadRequest, "invalid_time_range")]
    [InlineData("/api/incidents/inc%20x", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/incidents/inc-none", HttpStatusCode.NotFound, "unknown_incident")]
    [InlineData("/api/incidents/inc-none/evidence", HttpStatusCode.NotFound, "unknown_incident")]
    [InlineData("/api/incidents/inc-none/analyses", HttpStatusCode.NotFound, "unknown_incident")]
    [InlineData("/api/incidents/inc-waiting/evidence", HttpStatusCode.Conflict, "evidence_not_ready")]
    public async Task ErrorCases_ReturnTheirCode(string path, HttpStatusCode expected, string code)
    {
        database.RequireDocker();
        await CycleAsync<IIncidentRepository, bool>(r => r.OpenAsync(
            Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), _faultStart) with { IncidentId = "inc-waiting" }, Ct));

        var (status, body) = await GetAsync(path);

        Assert.Equal((expected, code), (status, body.GetProperty("code").GetString()));
    }

    [Theory]
    [InlineData("/api/incidents")]
    [InlineData("/api/incidents/inc-1")]
    [InlineData("/api/incidents/inc-1/evidence")]
    [InlineData("/api/incidents/inc-1/analyses")]
    [InlineData("/api/uptime")]
    [InlineData("/api/mttr")]
    public async Task NoToken_Returns401(string path)
    {
        database.RequireDocker();

        var (status, body) = await GetAsync(path, login: false);

        Assert.Equal((HttpStatusCode.Unauthorized, "unauthorized"), (status, body.GetProperty("code").GetString()));
    }
}
