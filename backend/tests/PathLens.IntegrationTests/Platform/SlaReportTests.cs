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
using PathLens.Application.Reports;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;
using PathLens.Infrastructure.Persistence.Scaffolded;
using PathLens.IntegrationTests.Support;
using Incident = PathLens.Domain.Incidents.Incident;

namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// BE-19 on the real platform database: the daily job stores each ended day once and fills the days it missed; the report
/// and its CSV show them, and a day without data reads <c>no_data</c>. Prometheus is a fake; the test sets the clock.
/// </summary>
[Collection(PlatformDatabaseCollection.Name)]
public sealed class SlaReportTests(PlatformDatabaseFixture database) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class MovableTime : TimeProvider
    {
        public DateTimeOffset? Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now ?? base.GetUtcNow();
    }

    /// <summary>The uptime of each day; a day that is not listed has no probes. Records which days were read.</summary>
    private sealed class FakeUptime : IProbeReader
    {
        public Dictionary<DateOnly, UptimeReading> Days { get; } = [];

        public List<DateOnly> Read { get; } = [];

        public bool Down { get; set; }

        public Task<IReadOnlyList<ProbeSample>> ReadAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<UptimeReading> ReadUptimeAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
        {
            if (Down)
            {
                throw new HttpRequestException("Prometheus is down");
            }

            Assert.Equal(("checkout", TimeSpan.FromDays(1)), (service, end - start));
            var day = DateOnly.FromDateTime(start.UtcDateTime);
            Read.Add(day);
            return Task.FromResult(Days.GetValueOrDefault(day) ?? new UptimeReading(null, 0));
        }
    }

    private readonly MovableTime _time = new();
    private readonly FakeUptime _uptime = new();
    private WebApplicationFactory<Program>? _app;

    private WebApplicationFactory<Program> App => _app ??= new PathLensApiFactory().WithWebHostBuilder(builder => builder
        .UseSetting("ConnectionStrings:Platform", database.SeededConnectionString)
        .UseSetting("Sla:TargetPct", "99")
        .UseSetting("Sla:MaxDays", "10")
        .ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_time);
            services.RemoveAll<IProbeReader>();
            services.AddSingleton<IProbeReader>(_uptime);
        }));

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_app is null)
        {
            return;
        }

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            await db.SlaDaily.ExecuteDeleteAsync(CancellationToken.None);
            await db.Incident.ExecuteDeleteAsync(CancellationToken.None);
        }

        await _app.DisposeAsync();
    }

    private static DateOnly March(int day) => new(2026, 3, day);

    private static DateTimeOffset At(int day, int hour, int minute = 0, int second = 0) => new(2026, 3, day, hour, minute, second, TimeSpan.Zero);

    private async Task<IReadOnlyList<DateOnly>> RunJobAsync(DateTimeOffset now)
    {
        _time.Now = now;
        try
        {
            await using var scope = App.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SlaDailyService>().RunCycleAsync(Ct);
        }
        finally
        {
            _time.Now = null;
        }
    }

    private async Task AddIncidentAsync(DateTimeOffset opened, DateTimeOffset resolved)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var incidents = scope.ServiceProvider.GetRequiredService<IIncidentRepository>();
        var incident = Incident.Open("checkout", new Symptom(SymptomKind.Slow, "x"), opened);
        Assert.True(await incidents.OpenAsync(incident, Ct));
        Assert.True(await incidents.ResolveAsync(incident.IncidentId, resolved, Ct));
    }

    private async Task<HttpResponseMessage> GetAsync(string path, bool login = true)
    {
        var client = App.CreateClient();
        if (login)
        {
            await using (var scope = App.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<UserSeeder>().SeedIfEmptyAsync(Ct);
            }

            using var answer = await client.PostAsJsonAsync(
                "/api/auth/login", new { username = PathLensApiFactory.ViewerUsername, password = PathLensApiFactory.ViewerPassword }, Ct);
            var token = JsonElement.Parse(await answer.Content.ReadAsStringAsync(Ct)).GetProperty("access_token").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.GetAsync(path, Ct);
    }

    [Fact]
    public async Task Job_StoresEndedDays_ReportAndCsvShowThem()
    {
        database.RequireDocker();
        _uptime.Days[March(8)] = new UptimeReading(100, 86400);
        _uptime.Days[March(10)] = new UptimeReading(95.55555, 3600);
        await AddIncidentAsync(At(8, 10), At(8, 10, 1));
        // Over midnight: opened on the 8th, resolved on the 9th, exactly at its first moment.
        await AddIncidentAsync(At(8, 23, 58), At(9, 0));

        // On the 11th at 09:00 Prometheus still has the whole of the 5th.
        Assert.Equal(Enumerable.Range(5, 6).Select(March), await RunJobAsync(At(11, 9)));
        Assert.Empty(await RunJobAsync(At(11, 9, 1)));

        using var response = await GetAsync("/api/sla/reports?from_day=2026-03-08&to_day=2026-03-12");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Ct);
        const string expected = """
            {
              "service": "checkout", "from_day": "2026-03-08", "to_day": "2026-03-12", "sla_target_pct": 99,
              "total": {
                "uptime_pct": 99.822, "uptime_status": "ok", "days_with_data": 2,
                "incidents_opened": 2, "incidents_resolved": 2, "mttr_s": 90, "met": true
              },
              "days": [
                {"day": "2026-03-08", "uptime_pct": 100, "uptime_status": "ok", "probe_samples": 86400, "incidents_opened": 2, "incidents_resolved": 1, "mttr_s": 60},
                {"day": "2026-03-09", "uptime_pct": null, "uptime_status": "no_data", "probe_samples": 0, "incidents_opened": 0, "incidents_resolved": 1, "mttr_s": 120},
                {"day": "2026-03-10", "uptime_pct": 95.556, "uptime_status": "ok", "probe_samples": 3600, "incidents_opened": 0, "incidents_resolved": 0, "mttr_s": null}
              ]
            }
            """;
        Assert.True(JsonElement.DeepEquals(JsonElement.Parse(expected), JsonElement.Parse(text)), text);

        using var export = await GetAsync("/api/sla/reports/export?from_day=2026-03-08&to_day=2026-03-12&format=csv");
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        Assert.Equal("sla-checkout-2026-03-08-2026-03-12.csv", export.Content.Headers.ContentDisposition?.FileName);
        Assert.Equal(
            "day,service,uptime_pct,uptime_status,probe_samples,incidents_opened,incidents_resolved,mttr_s\r\n"
            + "2026-03-08,checkout,100,ok,86400,2,1,60\r\n"
            + "2026-03-09,checkout,,no_data,0,0,1,120\r\n"
            + "2026-03-10,checkout,95.556,ok,3600,0,0,\r\n",
            await export.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Job_WaitsUntilTheDayIsComplete()
    {
        database.RequireDocker();
        await RunJobAsync(At(11, 12));

        Assert.Empty(await RunJobAsync(At(12, 0, 4, 59)));
        Assert.Equal([March(11)], await RunJobAsync(At(12, 0, 5)));
    }

    [Fact]
    public async Task Job_AfterALongBreak_FillsTheGap_AndReadsPrometheusOnlyForDaysItStillHas()
    {
        database.RequireDocker();
        await RunJobAsync(At(5, 12));
        _uptime.Read.Clear();

        Assert.Equal(Enumerable.Range(5, 9).Select(March), await RunJobAsync(At(14, 12)));
        Assert.Equal(Enumerable.Range(8, 6).Select(March), _uptime.Read);

        // Longer than any report: only the days that a report can show.
        Assert.Equal(Enumerable.Range(21, 10).Select(March), await RunJobAsync(At(31, 12)));
    }

    [Fact]
    public async Task Job_PrometheusDown_StoresNothing_AndTheNextCycleDoes()
    {
        database.RequireDocker();
        _uptime.Down = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => RunJobAsync(At(11, 12)));

        _uptime.Down = false;
        Assert.Equal(6, (await RunJobAsync(At(11, 12, 1))).Count);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("?from_day=2026-03-01&to_day=1.3.2026", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("?from_day=2026-03-02&to_day=2026-03-01", HttpStatusCode.BadRequest, "invalid_time_range")]
    [InlineData("?from_day=2026-03-01&to_day=2026-03-11", HttpStatusCode.BadRequest, "invalid_time_range")]
    [InlineData("?from_day=2026-03-01&to_day=2026-03-02&service=nope", HttpStatusCode.NotFound, "unknown_node")]
    public async Task ErrorCases_ReturnTheirCode_ForReportAndExport(string query, HttpStatusCode expected, string code)
    {
        database.RequireDocker();
        foreach (var path in new[] { "/api/sla/reports", "/api/sla/reports/export" })
        {
            using var response = await GetAsync(path + query);
            var body = JsonElement.Parse(await response.Content.ReadAsStringAsync(Ct));
            Assert.Equal((expected, code), (response.StatusCode, body.GetProperty("code").GetString()));
        }
    }

    [Fact]
    public async Task Export_OtherFormat_ValidationFailed_AndNoToken_Unauthorized()
    {
        database.RequireDocker();
        using var format = await GetAsync("/api/sla/reports/export?from_day=2026-03-01&to_day=2026-03-02&format=pdf");
        using var noToken = await GetAsync("/api/sla/reports?from_day=2026-03-01&to_day=2026-03-02", login: false);
        using var noTokenExport = await GetAsync("/api/sla/reports/export?from_day=2026-03-01&to_day=2026-03-02", login: false);

        Assert.Equal(HttpStatusCode.BadRequest, format.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noTokenExport.StatusCode);
    }
}
