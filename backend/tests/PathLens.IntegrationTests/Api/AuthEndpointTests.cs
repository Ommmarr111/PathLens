using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary><c>POST /api/auth/login</c> against the OpenAPI contract (LoginResponse, 400, 401).</summary>
public class AuthEndpointTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    [Fact]
    public async Task Login_RightCredentials_Returns200WithContractShape()
    {
        var (status, body) = await PostAsync(new { username = PathLensApiFactory.StubUsername, password = PathLensApiFactory.StubPassword });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Matches("^[0-9a-f]{64}$", body.GetProperty("access_token").GetString());
        Assert.Equal("stub", body.GetProperty("token_type").GetString());
        Assert.Equal(PathLensApiFactory.StubUsername, body.GetProperty("user").GetProperty("username").GetString());
        Assert.Equal("admin", body.GetProperty("user").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401InvalidCredentials()
    {
        var (status, body) = await PostAsync(new { username = PathLensApiFactory.StubUsername, password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("invalid_credentials", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_EmptyPassword_Returns400ValidationFailed()
    {
        var (status, body) = await PostAsync(new { username = PathLensApiFactory.StubUsername, password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("password", out _));
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> PostAsync(object request)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login", request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return (response.StatusCode, JsonDocument.Parse(text).RootElement.Clone());
    }
}
