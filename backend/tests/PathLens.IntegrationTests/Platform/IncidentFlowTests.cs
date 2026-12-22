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
        public Task<IReadOnlyList<ProbeSample>> ReadAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
        {
            var samples = new List<ProbeSample>();
            for (var t = start.AddSeconds(1); t <= end; t = t.AddSeconds(1))
            {
                samples.Add(new ProbeSample(t, true, 200, t > faultStart && t <= faultStart.AddSeconds(90) ? 205 : 5));
            }

            return Task.FromResult<IReadOnlyList<ProbeSample>>(samples);
        }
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
        public Task<IReadOnlyList<SpanModel>> GetSpansAsync(DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SpanModel>>([]);

        public Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private readonly MovableTime _time = new();
    private WebApplicationFactory<Program>? _app;

    private WebApplicationFactory<Program> App => _app ??= new PathLensApiFactory().WithWebHostBuilder(builder => builder
        .UseSetting("ConnectionStrings:Platform", database.SeededConnectionString)
        .UseSetting("Detection:SlowMs", "50")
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
    }

    [Theory]
    [InlineData("/api/incidents?status=closed", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/incidents?limit=0", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/incidents?start=2027-02-10T00:00:00Z", HttpStatusCode.BadRequest, "invalid_time_range")]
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
    public async Task NoToken_Returns401(string path)
    {
        database.RequireDocker();

        var (status, body) = await GetAsync(path, login: false);

        Assert.Equal((HttpStatusCode.Unauthorized, "unauthorized"), (status, body.GetProperty("code").GetString()));
    }
}
