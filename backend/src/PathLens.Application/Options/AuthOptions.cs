using System.ComponentModel.DataAnnotations;
using System.Text;
using PathLens.Application.Auth;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Auth:*</c>: JWT settings and the two users created when <c>app_user</c> is empty
/// (P2 Baseline §4.8; Guidelines Phase 2 Addendum §6.4, §8). Replaces the Phase 1 <c>Auth:Stub:*</c>.
/// The signing key and the passwords come from the environment only, never from the repository.
/// </summary>
public sealed class AuthOptions : IValidatableObject
{
    public const string SectionName = "Auth";

    /// <summary>HMAC-SHA256 needs a key of at least 256 bits (general knowledge; IdentityModel refuses shorter keys).</summary>
    public const int MinSigningKeyBytes = 32;

    public JwtOptions Jwt { get; set; } = new();

    public InitialUserOptions InitialAdmin { get; set; } = new();

    public InitialUserOptions InitialViewer { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Jwt.Issuer))
        {
            yield return new ValidationResult("Auth:Jwt:Issuer is required.", ["Jwt.Issuer"]);
        }

        if (string.IsNullOrWhiteSpace(Jwt.Audience))
        {
            yield return new ValidationResult("Auth:Jwt:Audience is required.", ["Jwt.Audience"]);
        }

        if (Encoding.UTF8.GetByteCount(Jwt.SigningKey ?? string.Empty) < MinSigningKeyBytes)
        {
            yield return new ValidationResult(
                $"Auth:Jwt:SigningKey must be at least {MinSigningKeyBytes} bytes.", ["Jwt.SigningKey"]);
        }

        if (Jwt.LifetimeMinutes is < 1 or > 1440)
        {
            yield return new ValidationResult("Auth:Jwt:LifetimeMinutes must be 1 to 1440.", ["Jwt.LifetimeMinutes"]);
        }

        foreach (var (name, user) in new[] { ("InitialAdmin", InitialAdmin), ("InitialViewer", InitialViewer) })
        {
            if (string.IsNullOrEmpty(user.Username) || string.IsNullOrEmpty(user.Password))
            {
                yield return new ValidationResult($"Auth:{name}:Username and Auth:{name}:Password are required.", [name]);
            }
        }

        if (!string.IsNullOrEmpty(InitialAdmin.Username) && InitialAdmin.Username == InitialViewer.Username)
        {
            yield return new ValidationResult("Auth:InitialAdmin and Auth:InitialViewer need different user names.", ["InitialViewer"]);
        }
    }
}

/// <summary><c>Auth:Jwt:*</c>.</summary>
public sealed class JwtOptions
{
    public string Issuer { get; set; } = "pathlens";

    public string Audience { get; set; } = "pathlens";

    public string? SigningKey { get; set; }

    /// <summary>8 hours: there is no refresh token, so this is how long a login lasts (D-077).</summary>
    public int LifetimeMinutes { get; set; } = 480;
}

/// <summary><c>Auth:InitialAdmin:*</c> or <c>Auth:InitialViewer:*</c>.</summary>
public sealed class InitialUserOptions
{
    public string? Username { get; set; }

    public string? Password { get; set; }
}
