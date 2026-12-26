using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PathLens.Application.Auth;
using PathLens.IntegrationTests.Support;

namespace PathLens.IntegrationTests.Api;

/// <summary>
/// <c>POST /api/auth/login</c> (OpenAPI v1.1 LoginResponse, 400, 401) and the token check on endpoints
/// that need one (P2 Baseline §5 cases 18, 19; Guidelines Phase 2 Addendum §6.4).
/// </summary>
public class AuthEndpointTests(PathLensApiFactory factory) : IClassFixture<PathLensApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_Admin_Returns200WithBearerJwt()
    {
        var (status, body) = await LoginAsync(PathLensApiFactory.AdminUsername, PathLensApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("bearer", body.GetProperty("token_type").GetString());
        Assert.Equal(28800, body.GetProperty("expires_in_s").GetInt32());
        Assert.Equal(3, body.GetProperty("access_token").GetString()!.Split('.').Length);
        Assert.Equal(PathLensApiFactory.AdminUsername, body.GetProperty("user").GetProperty("username").GetString());
        Assert.Equal("admin", body.GetProperty("user").GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_Viewer_ReturnsViewerRole()
    {
        var (status, body) = await LoginAsync(PathLensApiFactory.ViewerUsername, PathLensApiFactory.ViewerPassword);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("viewer", body.GetProperty("user").GetProperty("role").GetString());
    }

    [Theory]
    [InlineData(PathLensApiFactory.AdminUsername, "wrong")]
    [InlineData("nobody@pathlens.test", PathLensApiFactory.AdminPassword)]
    public async Task Login_WrongCredentials_Returns401InvalidCredentials(string username, string password)
    {
        var (status, body) = await LoginAsync(username, password);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("invalid_credentials", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_EmptyPassword_Returns400ValidationFailed()
    {
        var (status, body) = await LoginAsync(PathLensApiFactory.AdminUsername, "");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("password", out _));
    }

    [Theory]
    [InlineData("/test/auth/any-role")]
    [InlineData("/test/auth/admin")]
    public async Task ProtectedEndpoint_NoToken_Returns401Unauthorized(string path)
    {
        var (status, body, response) = await GetAsync(path, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task AdminEndpoint_ViewerToken_Returns403Forbidden()
    {
        var (status, body, _) = await GetAsync("/test/auth/admin", await TokenAsync(PathLensApiFactory.ViewerUsername, PathLensApiFactory.ViewerPassword));

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Equal("forbidden", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ProtectedEndpoints_RightRole_Return200WithUserName()
    {
        var viewer = await TokenAsync(PathLensApiFactory.ViewerUsername, PathLensApiFactory.ViewerPassword);
        var admin = await TokenAsync(PathLensApiFactory.AdminUsername, PathLensApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/test/auth/any-role", viewer)).Status);
        var (status, body, _) = await GetAsync("/test/auth/admin", admin);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(PathLensApiFactory.AdminUsername, body.GetProperty("user").GetString());
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("wrong-key")]
    [InlineData("wrong-audience")]
    [InlineData("garbage")]
    public async Task ProtectedEndpoint_BadToken_Returns401Unauthorized(string kind)
    {
        var (status, body, _) = await GetAsync("/test/auth/any-role", BadToken(kind));

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_SetsHttpOnlyCookie_ThatIsEnoughForAProtectedEndpoint()
    {
        using var login = await PostLoginAsync(PathLensApiFactory.AdminUsername, PathLensApiFactory.AdminPassword);

        var parts = login.Headers.GetValues("Set-Cookie").Single().Split("; ");
        Assert.StartsWith("pathlens_token=", parts[0]);
        Assert.Equal(["httponly", "max-age=28800", "path=/api", "samesite=strict"], parts[1..].Order());

        var (status, body, _) = await GetAsync("/test/auth/admin", token: null, cookie: parts[0]);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(PathLensApiFactory.AdminUsername, body.GetProperty("user").GetString());
    }

    [Fact]
    public async Task Login_WrongPassword_SetsNoCookie()
    {
        using var login = await PostLoginAsync(PathLensApiFactory.AdminUsername, "wrong");

        Assert.False(login.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("garbage")]
    public async Task ProtectedEndpoint_BadCookie_Returns401Unauthorized(string kind)
    {
        var (status, body, _) = await GetAsync("/test/auth/any-role", token: null, cookie: $"pathlens_token={BadToken(kind)}");

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ProtectedEndpoint_BadHeaderAndGoodCookie_HeaderWins()
    {
        var cookie = $"pathlens_token={await TokenAsync(PathLensApiFactory.AdminUsername, PathLensApiFactory.AdminPassword)}";

        var (status, _, _) = await GetAsync("/test/auth/any-role", BadToken("garbage"), cookie);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task Logout_WithoutToken_Returns204AndDeletesTheCookie()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/auth/logout", content: null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var parts = response.Headers.GetValues("Set-Cookie").Single().Split("; ");
        Assert.Equal("pathlens_token=", parts[0]);
        Assert.Contains("expires=Thu, 01 Jan 1970 00:00:00 GMT", parts);
        Assert.Contains("path=/api", parts);
    }

    [Theory]
    [InlineData("/api/health")]
    [InlineData("/api/topology")]
    [InlineData("/api/topology/health")]
    [InlineData("/api/paths?from=checkout&to=database")]
    [InlineData("/api/links/metrics")]
    [InlineData("/api/trace-records")]
    [InlineData("/api/trace-records/00000000000000000000000000000001")]
    public async Task Phase1Endpoint_NoToken_Returns401Unauthorized(string path)
    {
        var (status, body, _) = await GetAsync(path, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, status);
        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
    }

    [Fact]
    public void EveryApiEndpoint_NeedsAToken_ExceptLoginAndLogout()
    {
        var api = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("api/", StringComparison.Ordinal))
            .ToList();
        string[] Routes(Func<RouteEndpoint, bool> which) =>
            api.Where(which).Select(e => e.RoutePattern.RawText!).Distinct().Order(StringComparer.Ordinal).ToArray();

        Assert.True(api.Count > 10);
        Assert.Equal(["api/auth/login", "api/auth/logout"], Routes(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null));
        Assert.Empty(Routes(e => e.Metadata.GetMetadata<IAuthorizeData>() is null));
        Assert.Equal(["api/analysis", "api/topology", "api/topology/check"], Routes(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Roles == Roles.Admin)));
    }

    private static string BadToken(string kind)
    {
        if (kind == "garbage")
        {
            return "not.a.jwt";
        }

        var key = kind == "wrong-key" ? "another-signing-key-0123456789abcdef" : PathLensApiFactory.SigningKey;
        var now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "pathlens",
            Audience = kind == "wrong-audience" ? "someone-else" : "pathlens",
            Claims = new Dictionary<string, object> { ["sub"] = PathLensApiFactory.AdminUsername, ["role"] = Roles.Admin },
            IssuedAt = now.AddHours(-2),
            NotBefore = now.AddHours(-2),
            Expires = kind == "expired" ? now.AddMinutes(-1) : now.AddHours(1),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
        });
    }

    private async Task<string> TokenAsync(string username, string password)
    {
        var (status, body) = await LoginAsync(username, password);
        Assert.Equal(HttpStatusCode.OK, status);
        return body.GetProperty("access_token").GetString()!;
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> LoginAsync(string username, string password)
    {
        using var response = await PostLoginAsync(username, password);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return (response.StatusCode, JsonDocument.Parse(text).RootElement.Clone());
    }

    private async Task<HttpResponseMessage> PostLoginAsync(string username, string password)
    {
        // The initial users are created by a background service at start-up: make sure it ran.
        await factory.Services.CreateScope().ServiceProvider.GetRequiredService<UserSeeder>().SeedIfEmptyAsync(Ct);

        using var client = factory.CreateClient();
        return await client.PostAsJsonAsync("/api/auth/login", new { username, password }, Ct);
    }

    private async Task<(HttpStatusCode Status, JsonElement Body, HttpResponseMessage Response)> GetAsync(string path, string? token, string? cookie = null)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return (response.StatusCode, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone(), response);
    }
}
