using System.Net;
using System.Text.Json;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>Every error code comes back with the right HTTP status and the ProblemDetails shape (Guidelines §6.5).</summary>
public class ErrorResponseTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Theory]
    [InlineData("validation_failed", 400)]
    [InlineData("invalid_time_range", 400)]
    [InlineData("invalid_credentials", 401)]
    [InlineData("unknown_node", 404)]
    [InlineData("unknown_link", 404)]
    [InlineData("unknown_trace", 404)]
    [InlineData("no_path", 422)]
    [InlineData("topology_not_loaded", 500)]
    [InlineData("internal_error", 500)]
    [InlineData("upstream_error", 502)]
    [InlineData("upstream_unavailable", 503)]
    [InlineData("platform_db_unavailable", 503)]
    [InlineData("upstream_timeout", 504)]
    public async Task ExpectedError_AnyCode_ReturnsMappedStatusAndCode(string code, int expectedStatus)
    {
        var (status, body) = await GetProblemAsync($"/test/errors/{code}");

        Assert.Equal(expectedStatus, status);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.Equal("Test error", body.GetProperty("title").GetString());
        Assert.False(body.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task ExpectedError_ValidationWithFields_Returns400WithErrors()
    {
        var (status, body) = await GetProblemAsync("/test/errors-with-fields");

        Assert.Equal(400, status);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.Equal("must differ from from", body.GetProperty("errors").GetProperty("to")[0].GetString());
    }

    [Theory]
    [InlineData("upstream_unavailable", 503, "Prometheus unreachable")]
    [InlineData("upstream_timeout", 504, "Tempo timeout")]
    [InlineData("upstream_error", 502, "Prometheus error")]
    [InlineData("platform_db_unavailable", 503, "Platform database unavailable")]
    public async Task Exception_FromOutsideSource_ReturnsMappedStatusAndCode(string kind, int expectedStatus, string expectedTitle)
    {
        var (status, body) = await GetProblemAsync($"/test/throw/{kind}");

        Assert.Equal(expectedStatus, status);
        Assert.Equal(kind, body.GetProperty("code").GetString());
        Assert.Equal(expectedTitle, body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Exception_Unexpected_Returns500WithoutDetails()
    {
        using var client = factory.CreateViewerClient();
        using var response = await client.GetAsync("/test/throw/other", TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("internal_error", JsonDocument.Parse(text).RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("secret internal detail", text);
        Assert.DoesNotContain("InvalidOperationException", text);
    }

    [Theory]
    [InlineData("/test/validate?limit=0")]
    [InlineData("/test/validate?limit=abc")]
    public async Task AutomaticValidation_InvalidParameter_Returns400ValidationFailed(string url)
    {
        var (status, body) = await GetProblemAsync(url);

        Assert.Equal(400, status);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.Equal("Validation failed", body.GetProperty("title").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("limit", out _));
    }

    private async Task<(int Status, JsonElement Body)> GetProblemAsync(string url)
    {
        using var client = factory.CreateViewerClient();
        using var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return ((int)response.StatusCode, JsonDocument.Parse(text).RootElement.Clone());
    }
}
