using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace PathLens.Api.Auth;

/// <summary>
/// The login token in an HttpOnly cookie for the UI (D-078): the browser sends it back by itself and
/// JavaScript cannot read it. Scripts may still send <c>Authorization: Bearer</c>; that header wins.
/// SameSite=Strict keeps the cookie off requests started by other sites, so it needs no CSRF token.
/// </summary>
public static class TokenCookie
{
    public const string Name = "pathlens_token";

    public static void Append(HttpResponse response, string accessToken, int expiresInS)
    {
        var options = Options(response);
        options.MaxAge = TimeSpan.FromSeconds(expiresInS);
        response.Cookies.Append(Name, accessToken, options);
    }

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(response));

    /// <summary>For <see cref="JwtBearerEvents.OnMessageReceived"/>: use the cookie when there is no Authorization header.</summary>
    public static Task ReadAsync(MessageReceivedContext context)
    {
        if (context.Request.Headers.Authorization.Count == 0)
        {
            context.Token = context.Request.Cookies[Name];
        }

        return Task.CompletedTask;
    }

    // Secure only on https: the lab serves the UI over plain http.
    private static CookieOptions Options(HttpResponse response) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = response.HttpContext.Request.IsHttps,
        Path = "/api",
    };
}
