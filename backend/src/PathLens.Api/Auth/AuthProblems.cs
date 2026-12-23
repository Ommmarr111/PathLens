using Microsoft.AspNetCore.Authentication.JwtBearer;
using PathLens.Api.Errors;
using PathLens.Application.Common;

namespace PathLens.Api.Auth;

/// <summary>
/// The 401 and 403 of the JWT check as ProblemDetails with the contract codes <c>unauthorized</c> and
/// <c>forbidden</c>, instead of the framework's empty responses (Guidelines Phase 2 Addendum §6.4).
/// Also where the token is read from: the header, or <see cref="TokenCookie"/>.
/// </summary>
public static class AuthProblems
{
    public static void Apply(JwtBearerOptions options)
    {
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = TokenCookie.ReadAsync,
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, "Unauthorized",
                    "A valid bearer token is required.");
            },
            OnForbidden = context =>
                WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Forbidden",
                    "Your role may not call this operation."),
        };
    }

    private static Task WriteAsync(HttpContext httpContext, int status, string code, string title, string detail) =>
        TypedResults.Problem(ProblemFactory.Create(status, code, title, detail)).ExecuteAsync(httpContext);
}
