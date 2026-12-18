using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PathLens.Application.Abstractions;
using PathLens.Application.Auth;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Auth;

/// <summary>
/// Issues HMAC-SHA256 signed JWTs with the claims <c>sub</c> (user name) and <c>role</c>
/// (P2 Baseline §4.8). <see cref="JwtAuthentication"/> validates them with the same settings.
/// </summary>
public sealed class JwtTokenIssuer(IOptions<AuthOptions> options, TimeProvider time) : ITokenIssuer
{
    private readonly JwtOptions _jwt = options.Value.Jwt;
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedToken Issue(string username, string role)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var lifetime = TimeSpan.FromMinutes(_jwt.LifetimeMinutes);
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            Subject = new ClaimsIdentity([new Claim(JwtAuthentication.NameClaim, username), new Claim(JwtAuthentication.RoleClaim, role)]),
            IssuedAt = now,
            NotBefore = now,
            Expires = now + lifetime,
            SigningCredentials = new SigningCredentials(JwtAuthentication.SigningKey(_jwt), SecurityAlgorithms.HmacSha256),
        });
        return new IssuedToken(token, (int)lifetime.TotalSeconds);
    }
}
