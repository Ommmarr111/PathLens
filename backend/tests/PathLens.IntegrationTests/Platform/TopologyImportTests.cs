using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PathLens.Application.Incidents;
using PathLens.Application.Reports;
using PathLens.Domain.Incidents;
using PathLens.Infrastructure.Persistence.Scaffolded;
using PathLens.IntegrationTests.Support;
using Incident = PathLens.Infrastructure.Persistence.Scaffolded.Incident;

namespace PathLens.IntegrationTests.Platform;

/// <summary>
/// Another network in the place of v6 (D-091), from the file to every endpoint that reads the topology. Each test has a
/// database of its own, because the others expect v6.
/// </summary>
[Collection(PlatformDatabaseCollection.Name)]
public class TopologyImportTests(PlatformDatabaseFixture database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string PathOf(string file) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "topology", file);

    private static object Body(string file) => new { content = File.ReadAllText(PathOf(file)) };

    private static WebApplicationFactory<Program> App(string connectionString, string? topologyFile = null) =>
        new PathLensApiFactory().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:Platform", connectionString)
            .UseSetting("Topology:File", topologyFile)
            .UseSetting("Prometheus:BaseUrl", "http://127.0.0.1:1")
            .UseSetting("Tempo:BaseUrl", "http://127.0.0.1:1"));

    private static PlatformDbContext Context(string connectionString) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connectionString).Options);

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonElement.Parse(await response.Content.ReadAsStringAsync(Ct));

    private static async Task<string?> LabelAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/topology", Ct))).GetProperty("version_label").GetString();

    private static string[] Links(JsonElement path) => path.GetProperty("links").EnumerateArray().Select(l => l.GetString()!).ToArray();

    [Fact]
    public async Task Import_OtherNetwork_ReplacesTheTopologyEverywhere_AndKeepsTheHistory()
    {
        var connection = await database.CreateDatabaseAsync("import_shop");
        await using (var context = Context(connection))
        {
            context.Incident.Add(new Incident
            {
                IncidentId = "inc-old", AffectedService = "checkout", SymptomKind = "slow", SymptomDescription = "slow", Status = "open",
                OpenedAt = DateTime.UtcNow.AddMinutes(-3), Detector = "static", DetectorVersion = "1",
            });
            context.SlaDaily.Add(new SlaDaily
            {
                Day = new DateOnly(2026, 12, 1), Service = "checkout", UptimeStatus = "no_data", ComputedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync(Ct);
        }

        await using var app = App(connection);
        using var admin = app.CreateAdminClient();

        // Looking at a file changes nothing.
        var check = await admin.PostAsJsonAsync("/api/topology/check", Body("shop.yaml"), Ct);
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        Assert.Equal("shop", (await JsonAsync(check)).GetProperty("version_label").GetString());
        Assert.Equal("v6", await LabelAsync(admin));

        var response = await admin.PostAsJsonAsync("/api/topology", Body("shop.yaml"), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var imported = await JsonAsync(response);
        Assert.Equal(["version_label", "monitoring", "nodes", "links"], imported.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            """{"service":"shop","service_node":"web1","client_node":"desk","database_node":"sql1","dns_node":"ns1"}""",
            imported.GetProperty("monitoring").GetRawText());

        // What is stored is what was answered, and a viewer sees it at once.
        using var viewer = app.CreateViewerClient();
        var stored = await JsonAsync(await viewer.GetAsync("/api/topology", Ct));
        Assert.Equal(imported.GetRawText(), stored.GetRawText());
        Assert.Equal("shop", (await JsonAsync(await viewer.GetAsync("/api/health", Ct))).GetProperty("topology").GetProperty("version_label").GetString());

        // Three ways have the same length; the link IDs decide (as text, so L4 comes before L40).
        Assert.Equal(["L1", "L2", "L4", "L6"], Links(await JsonAsync(await viewer.GetAsync("/api/paths?from=desk&to=web1", Ct))));
        Assert.Equal(["L6", "L9", "L10"], Links(await JsonAsync(await viewer.GetAsync("/api/paths?from=web1&to=ns1", Ct))));
        Assert.Equal(HttpStatusCode.NotFound, (await viewer.GetAsync("/api/paths?from=checkout&to=database", Ct)).StatusCode);

        // Reports are about the new service now.
        await using var scope = app.Services.CreateAsyncScope();
        var reported = scope.ServiceProvider.GetRequiredService<ReportedService>();
        Assert.Equal("shop", (await reported.ResolveAsync(null, Ct)).Value);
        Assert.False((await reported.ResolveAsync("checkout", Ct)).IsSuccess);

        // The old network's incident is over, and its records are still there.
        await using var after = Context(connection);
        var incident = await after.Incident.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(("inc-old", "checkout", "resolved"), (incident.IncidentId, incident.AffectedService, incident.Status));
        Assert.InRange(incident.ResolvedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(1, await after.SlaDaily.CountAsync(Ct));
        Assert.Equal(["file", "upload"], await after.TopologyMeta.OrderBy(m => m.LoadedAt).Select(m => m.Source).ToListAsync(Ct));

        // And back.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/topology", Body("lab.yaml"), Ct)).StatusCode);
        Assert.Equal(["L5", "L2", "L3", "L6"], Links(await JsonAsync(await viewer.GetAsync("/api/paths?from=checkout&to=database", Ct))));
    }

    [Fact]
    public async Task Import_IsForAdmins_AndABrokenFileChangesNothing()
    {
        await using var app = App(await database.CreateDatabaseAsync("import_refused"));
        using var admin = app.CreateAdminClient();
        using var viewer = app.CreateViewerClient();
        foreach (var path in new[] { "/api/topology", "/api/topology/check" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync(path, Body("shop.yaml"), Ct)).StatusCode);

            var broken = await admin.PostAsJsonAsync(path, new { content = File.ReadAllText(PathOf("shop.yaml")).Replace("service: shop", "service: shpo") }, Ct);
            Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
            var problem = await JsonAsync(broken);
            Assert.Equal("validation_failed", problem.GetProperty("code").GetString());
            Assert.Equal(
                "monitoring: service 'shpo' is not under services of any node",
                Assert.Single(problem.GetProperty("errors").GetProperty("content").EnumerateArray()).GetString());

            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(path, new { }, Ct)).StatusCode);
            using var text = new StringContent("version: 1", Encoding.UTF8, "text/plain");
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(path, text, Ct)).StatusCode);
        }

        Assert.Equal("v6", await LabelAsync(viewer));
    }

    [Fact]
    public async Task Import_IntoAnEmptyDatabase_LoadsTheFirstTopology()
    {
        database.RequireDocker();
        var connection = await database.CreateDatabaseAsync("import_empty");
        await using (var context = Context(connection))
        {
            await context.Database.ExecuteSqlRawAsync(
                "TRUNCATE monitoring, alias, service, link, interface, node, topology_meta", Ct);
        }

        await using var app = App(connection);
        using var admin = app.CreateAdminClient();
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.GetAsync("/api/topology", Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/topology", Body("shop.yaml"), Ct)).StatusCode);

        Assert.Equal("shop", await LabelAsync(admin));
    }

    [Fact]
    public async Task Import_NetworkWithoutMonitoring_IsShown_AndNothingIsWatched()
    {
        await using var app = App(await database.CreateDatabaseAsync("import_unwatched"));
        using var admin = app.CreateAdminClient();
        var file = File.ReadAllText(PathOf("shop.yaml"));
        var start = file.IndexOf("monitoring:", StringComparison.Ordinal);
        file = file.Remove(start, file.IndexOf("nodes:", StringComparison.Ordinal) - start);

        var response = await admin.PostAsJsonAsync("/api/topology", new { content = file }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await JsonAsync(response)).GetProperty("monitoring").ValueKind);
        // Prometheus and Tempo are down here: these answers come without asking them.
        Assert.Empty((await JsonAsync(await admin.GetAsync("/api/trace-records", Ct))).GetProperty("records").EnumerateArray());
        var uptime = await admin.GetAsync("/api/uptime", Ct);
        Assert.Equal(HttpStatusCode.NotFound, uptime.StatusCode);
        Assert.Equal("The topology names no service to watch (monitoring).", (await JsonAsync(uptime)).GetProperty("detail").GetString());
        await using var scope = app.Services.CreateAsyncScope();
        Assert.IsType<IncidentDecision.None>(await scope.ServiceProvider.GetRequiredService<DetectionService>().RunCycleAsync(Ct));
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<SlaDailyService>().RunCycleAsync(Ct));
    }

    [Fact]
    public async Task StartUp_LoadsAChangedFile_AndKeepsTheTopologyWhenTheFileIsBroken()
    {
        var connection = await database.CreateDatabaseAsync("import_start");
        var file = Path.Combine(Directory.CreateTempSubdirectory("pathlens-topology").FullName, "topology.yaml");
        File.Copy(PathOf("shop.yaml"), file);
        await using (var app = App(connection, file))
        {
            using var client = app.CreateViewerClient();
            for (var i = 0; i < 100 && await LabelAsync(client) != "shop"; i++)
            {
                await Task.Delay(100, Ct);
            }

            Assert.Equal("shop", await LabelAsync(client));
        }

        await File.WriteAllTextAsync(file, "nodes: 5", Ct);
        await using (var app = App(connection, file))
        {
            using var client = app.CreateViewerClient();
            await Task.Delay(1000, Ct);
            Assert.Equal("shop", await LabelAsync(client));
        }
    }

    /// <summary>A grid of 36 routers has far too many ways from corner to corner to look at each of them.</summary>
    [Fact]
    public async Task Paths_InANetworkWithManyWays_AreFoundAtOnce()
    {
        const int size = 6;
        var ports = new Dictionary<string, List<string>>();
        var links = new List<string>();
        void Connect(string a, string b)
        {
            var n = links.Count + 1;
            var ends = new[] { a, b }.Select((node, i) =>
            {
                var list = ports.TryGetValue(node, out var found) ? found : ports[node] = [];
                var id = $"{node}:p{list.Count}";
                list.Add($$"""{id: "{{id}}", ip: 10.1.{{n}}.{{i + 1}}, link: L{{n}}}""");
                return id;
            }).ToArray();
            links.Add($$"""  - {id: L{{n}}, a: "{{ends[0]}}", b: "{{ends[1]}}", capacity_mbps: 10}""");
        }

        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                if (column + 1 < size)
                {
                    Connect($"r{row}-{column}", $"r{row}-{column + 1}");
                }

                if (row + 1 < size)
                {
                    Connect($"r{row}-{column}", $"r{row + 1}-{column}");
                }
            }
        }

        var nodes = ports.Select(p => $$"""  - {id: {{p.Key}}, type: router, interfaces: [{{string.Join(", ", p.Value)}}]}""");
        var content = $"nodes:\n{string.Join('\n', nodes)}\nlinks:\n{string.Join('\n', links)}\n";
        await using var app = App(await database.CreateDatabaseAsync("import_grid"));
        using var admin = app.CreateAdminClient();
        var response = await admin.PostAsJsonAsync("/api/topology", new { content }, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var path = await JsonAsync(await admin.GetAsync("/api/paths?from=r0-0&to=r5-5", Ct));

        Assert.Equal(10, Links(path).Length);
    }
}
