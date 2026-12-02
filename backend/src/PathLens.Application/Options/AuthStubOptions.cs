using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Auth:Stub:*</c>: the one Phase 1 login user (Baseline §4.4, Guidelines §6.7, §10).
/// Username and password come from the environment only. They become required with the login stub.
/// </summary>
public sealed class AuthStubOptions : IValidatableObject
{
    public const string SectionName = "Auth:Stub";

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string Role { get; set; } = "admin";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Roles from the API contract (LoginResponse.user.role).
        if (Role != "admin" && Role != "viewer")
        {
            yield return new ValidationResult("Role must be 'admin' or 'viewer'.", [nameof(Role)]);
        }
    }
}
