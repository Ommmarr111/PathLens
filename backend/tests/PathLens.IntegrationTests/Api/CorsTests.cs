using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>CORS allows only the configured origin (Guidelines §6.7).</summary>
public class CorsTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Fact]
    public async Task Request_FromConfiguredOrigin_IsAllowed()
    {
        var allowOrigin = await GetAllowOriginHeaderAsync(PathLensApiFactory.AllowedOrigin);

        Assert.Equal(PathLensApiFactory.AllowedOrigin, allowOrigin);
    }

    [Fact]
    public async Task Request_FromOtherOrigin_IsBlocked()
    {
        var allowOrigin = await GetAllowOriginHeaderAsync("http://evil.test");

        Assert.Null(allowOrigin);
    }

    private async Task<string?> GetAllowOriginHeaderAsync(string origin)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        request.Headers.Add("Origin", origin);

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        return response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values)
            ? values.Single()
            : null;
    }
}
