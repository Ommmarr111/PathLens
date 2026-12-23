using System.Net;
using System.Text;
using System.Text.Json;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>
/// Bad input found by the Schemathesis contract tests (FE-8, D-041): empty or repeated query values,
/// and a login body that is not JSON, answer 400 <c>validation_failed</c> as the contract says.
/// </summary>
public class StrictInputTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Theory]
    [InlineData("/api/trace-records?start=", "start")]
    [InlineData("/api/trace-records?start=%0D", "start")]
    [InlineData("/api/trace-records?limit=%20", "limit")]
    [InlineData("/api/trace-records?limit=5&limit=6", "limit")]
    [InlineData("/api/links/metrics?link_ids=", "link_ids")]
    public async Task EmptyOrRepeatedQueryValue_Returns400ValidationFailed(string url, string parameter)
    {
        using var client = factory.CreateViewerClient();
        using var response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        var body = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty(parameter, out _));
    }

    [Fact]
    public async Task Login_WithoutBody_Returns400ValidationFailed()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/auth/login", null, TestContext.Current.CancellationToken);
        var body = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_TextBody_Returns400ValidationFailed()
    {
        using var client = factory.CreateClient();
        using var content = new StringContent("admin", Encoding.UTF8, "text/plain");
        using var response = await client.PostAsync("/api/auth/login", content, TestContext.Current.CancellationToken);
        var body = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
