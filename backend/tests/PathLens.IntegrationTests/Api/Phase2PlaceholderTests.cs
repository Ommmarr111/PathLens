using System.Net;
using System.Text.Json;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>The <c>x-phase2</c> operations of the OpenAPI contract answer 501 <c>NotImplementedPhase2</c> (D-040).</summary>
public class Phase2PlaceholderTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Theory]
    [InlineData("GET", "/api/incidents")]
    [InlineData("GET", "/api/uptime")]
    [InlineData("GET", "/api/mttr")]
    [InlineData("GET", "/api/sla/reports")]
    [InlineData("POST", "/api/analysis")]
    public async Task Placeholder_Returns501ProblemWithInternalError(string method, string path)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(501, body.GetProperty("status").GetInt32());
        Assert.Equal("Not implemented in Phase 1", body.GetProperty("title").GetString());
        Assert.Equal("internal_error", body.GetProperty("code").GetString());
    }
}
