using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Platform;

/// <summary><c>/api/topology</c> and <c>/api/paths</c> on the real platform database (Baseline §5).</summary>
[Collection(PlatformDatabaseCollection.Name)]
public class TopologyApiTests(PlatformDatabaseFixture database)
{
    private HttpClient Client(string connectionString)
    {
        database.RequireDocker();
        return new PathLensApiFactory()
            .WithWebHostBuilder(builder => builder
                .UseSetting("ConnectionStrings:Platform", connectionString)
                // Unreachable without a DNS lookup: port 1 on loopback refuses at once. A made-up host name
                // made these tests flaky on CI runners, where the lookup itself sometimes passed the 5 s
                // timeout and turned the expected 503 into a 504.
                .UseSetting("Prometheus:BaseUrl", "http://127.0.0.1:1")
                .UseSetting("Tempo:BaseUrl", "http://127.0.0.1:1"))
            .CreateViewerClient();
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

    [Fact]
    public async Task GetTopology_Seeded_ReturnsContractShape()
    {
        var response = await Client(database.SeededConnectionString).GetAsync("/api/topology", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal("v6", json.GetProperty("version_label").GetString());
        Assert.Equal(7, json.GetProperty("nodes").GetArrayLength());
        Assert.Equal(6, json.GetProperty("links").GetArrayLength());
        var r1 = json.GetProperty("nodes").EnumerateArray().First(n => n.GetProperty("id").GetString() == "R1");
        Assert.Equal("router", r1.GetProperty("type").GetString());
        var eth0 = r1.GetProperty("interfaces")[0];
        Assert.Equal("R1:eth0", eth0.GetProperty("id").GetString());
        Assert.Equal("10.0.2.1", eth0.GetProperty("ip").GetString());
        Assert.Equal("L2", eth0.GetProperty("link_id").GetString());
        var l2 = json.GetProperty("links")[0];
        Assert.Equal("R1:eth0", l2.GetProperty("a").GetString());
        Assert.Equal(10, l2.GetProperty("capacity_mbps").GetInt32());
        Assert.Equal("10.0.2.0/24", l2.GetProperty("subnet").GetString());
    }

    [Fact]
    public async Task GetPath_CheckoutToDatabase_MatchesContractExample()
    {
        var response = await Client(database.SeededConnectionString)
            .GetAsync("/api/paths?from=checkout&to=database", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal(["L5", "L2", "L3", "L6"], json.GetProperty("links").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal(["R2", "R1", "R3"], json.GetProperty("routers").EnumerateArray().Select(r => r.GetString()));
        var hop4 = json.GetProperty("hops")[3];
        Assert.Equal(4, hop4.GetProperty("hop_no").GetInt32());
        Assert.Equal("R3:eth1", hop4.GetProperty("egress_interface").GetString());
        Assert.Equal("database:eth0", hop4.GetProperty("ingress_interface").GetString());
        Assert.Equal(100, hop4.GetProperty("capacity_mbps").GetInt32());
    }

    [Theory]
    [InlineData("/api/paths?to=database", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/paths?from=checkout&to=checkout", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/paths?from=check%20out&to=database", HttpStatusCode.BadRequest, "validation_failed")]
    [InlineData("/api/paths?from=gateway&to=database", HttpStatusCode.NotFound, "unknown_node")]
    [InlineData("/api/paths?from=checkout&to=Database", HttpStatusCode.NotFound, "unknown_node")]
    public async Task GetPath_BadRequests_ReturnTheContractCode(string url, HttpStatusCode status, string code)
    {
        var response = await Client(database.SeededConnectionString).GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("/api/topology")]
    [InlineData("/api/paths?from=checkout&to=database")]
    public async Task Endpoints_Unseeded_Return500TopologyNotLoaded(string url)
    {
        var response = await Client(database.UnseededConnectionString).GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("topology_not_loaded", (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetTopology_DatabaseDown_Returns503()
    {
        // Edge case 2: nothing listens on this port.
        var response = await Client("Host=127.0.0.1;Port=1;Database=platform;Username=postgres;Timeout=2")
            .GetAsync("/api/topology", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("platform_db_unavailable", (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetHealth_SeededWithoutPrometheusAndTempo_IsDegradedWithTopology()
    {
        // Prometheus and Tempo point at a closed port (see Client).
        var response = await Client(database.SeededConnectionString).GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal("degraded", json.GetProperty("status").GetString());
        var components = json.GetProperty("components");
        Assert.Equal("ok", components.GetProperty("platform_db").GetString());
        Assert.Equal("unavailable", components.GetProperty("prometheus").GetString());
        Assert.Equal("unavailable", components.GetProperty("tempo").GetString());
        Assert.Equal("estimated", components.GetProperty("server_time_source").GetProperty("active").GetString());
        Assert.Equal("v6", json.GetProperty("topology").GetProperty("version_label").GetString());
        Assert.EndsWith("Z", json.GetProperty("time").GetString());
    }

    [Fact]
    public async Task GetHealth_Unseeded_TopologyIsNull()
    {
        var response = await Client(database.UnseededConnectionString).GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await JsonAsync(response)).GetProperty("topology").ValueKind);
    }

    [Fact]
    public async Task GetHealth_DatabaseDown_Returns503()
    {
        var response = await Client("Host=127.0.0.1;Port=1;Database=platform;Username=postgres;Timeout=2")
            .GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("platform_db_unavailable", (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("/api/links/metrics")]
    [InlineData("/api/links/metrics?link_ids=L2,L3")]
    [InlineData("/api/topology/health")]
    public async Task MetricsEndpoints_PrometheusUnreachable_Return503(string url)
    {
        // Edge case 3: Prometheus is the main source here. It points at a closed port (see Client).
        var response = await Client(database.SeededConnectionString).GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("upstream_unavailable", (await JsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("/api/links/metrics?link_ids=L2,L9", HttpStatusCode.NotFound, "unknown_link")]
    [InlineData("/api/links/metrics?link_ids=link2", HttpStatusCode.BadRequest, "validation_failed")]
    public async Task GetLinkMetrics_BadLinkIds_AreCheckedBeforePrometheus(string url, HttpStatusCode status, string code)
    {
        var response = await Client(database.SeededConnectionString).GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await JsonAsync(response)).GetProperty("code").GetString());
    }
}
