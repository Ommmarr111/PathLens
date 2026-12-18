using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Auth;

/// <summary>
/// JWT bearer validation with the settings of <c>Auth:Jwt:*</c> (P2 Baseline §4.8). The 401 and 403
/// bodies are written by the Api (ProblemDetails with <c>unauthorized</c> / <c>forbidden</c>).
/// </summary>
public static class JwtAuthentication
{
    public const string NameClaim = "sub";
    public const string RoleClaim = "role";

    public static SymmetricSecurityKey SigningKey(JwtOptions jwt) => new(Encoding.UTF8.GetBytes(jwt.SigningKey!));

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((bearer, auth) =>
            {
                var jwt = auth.Value.Jwt;
                // Keep the claim names as issued ("sub", "role") instead of the long .NET claim types.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = SigningKey(jwt),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = NameClaim,
                    RoleClaimType = RoleClaim,
                    ClockSkew = TimeSpan.Zero,
                };
            });
        services.AddAuthorization();
        return services;
    }
}
