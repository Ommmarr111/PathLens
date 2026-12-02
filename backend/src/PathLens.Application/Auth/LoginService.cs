using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Common;
using PathLens.Application.Options;

namespace PathLens.Application.Auth;

/// <summary>
/// Phase 1 login stub (Baseline §4.4, Guidelines §6.7): one user from <c>Auth:Stub:*</c>.
/// Returns a random token that no endpoint checks. The password is never logged.
/// </summary>
public sealed class LoginService(IOptions<AuthStubOptions> options, ILogger<LoginService> logger)
{
    private readonly AuthStubOptions _stub = options.Value;

    public Result<LoginResult> Login(string? username, string? password)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrEmpty(username))
        {
            errors["username"] = ["is required"];
        }

        if (string.IsNullOrEmpty(password))
        {
            errors["password"] = ["is required"];
        }

        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        if (!_stub.IsConfigured)
        {
            logger.LogWarning("Login rejected for {Username}: Auth:Stub:Username or Auth:Stub:Password is not set", username);
            return InvalidCredentials();
        }

        // Both compared in constant time, so the response time does not reveal which part was wrong.
        var usernameMatches = FixedTimeEquals(username!, _stub.Username!);
        var passwordMatches = FixedTimeEquals(password!, _stub.Password!);
        if (!(usernameMatches & passwordMatches))
        {
            logger.LogWarning("Login rejected for {Username}: wrong username or password", username);
            return InvalidCredentials();
        }

        logger.LogInformation("Login accepted for {Username}", username);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        return new LoginResult(token, _stub.Username!, _stub.Role);
    }

    private static Error InvalidCredentials() => new(ErrorCodes.InvalidCredentials, "Invalid credentials");

    private static bool FixedTimeEquals(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));
}
