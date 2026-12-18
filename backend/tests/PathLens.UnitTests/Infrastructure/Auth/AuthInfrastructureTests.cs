using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using PathLens.Application.Options;
using PathLens.Infrastructure.Auth;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Infrastructure.Auth;

public class AuthInfrastructureTests
{
    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly JwtOptions Jwt = new() { SigningKey = "unit-test-signing-key-0123456789abcdef", LifetimeMinutes = 60 };

    [Fact]
    public void PasswordHasher_HashThenVerify_MatchesOnlyTheRightPassword()
    {
        var hasher = new AspNetPasswordHasher();
        var hash = hasher.Hash("secret");

        Assert.DoesNotContain("secret", hash);
        Assert.True(hasher.Verify(hash, "secret"));
        Assert.False(hasher.Verify(hash, "Secret"));
        Assert.False(hasher.Verify("not-a-hash", "secret"));
    }

    [Fact]
    public async Task TokenIssuer_Token_ValidatesWithSubRoleIssuerAudienceAndLifetime()
    {
        var now = new DateTimeOffset(2027, 2, 10, 14, 0, 0, TimeSpan.Zero);
        var issuer = new JwtTokenIssuer(MsOptions.Create(new AuthOptions { Jwt = Jwt }), new FixedTime(now));

        var token = issuer.Issue("admin@pathlens.local", "admin");

        Assert.Equal(3600, token.ExpiresInS);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.AccessToken, new TokenValidationParameters
        {
            ValidIssuer = Jwt.Issuer,
            ValidAudience = Jwt.Audience,
            IssuerSigningKey = JwtAuthentication.SigningKey(Jwt),
            ValidateLifetime = false,
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal("admin@pathlens.local", result.Claims["sub"]);
        Assert.Equal("admin", result.Claims["role"]);
        var jwt = (JsonWebToken)result.SecurityToken;
        Assert.Equal(now.UtcDateTime.AddMinutes(60), jwt.ValidTo);
    }
}
