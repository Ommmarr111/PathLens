using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;

namespace PathLens.Application.Auth;

/// <summary>
/// <c>POST /api/auth/login</c> (P2 Baseline §4.8): checks the user in <c>app_user</c> and issues a JWT.
/// Replaces the Phase 1 stub. Passwords and tokens are never logged.
/// </summary>
public sealed class AuthService(
    IUserRepository users,
    IPasswordHasher hasher,
    ITokenIssuer tokens,
    ILogger<AuthService> logger)
{
    // Checked when the user does not exist, so an unknown name costs the same time as a wrong password.
    // A hash of a random throw-away value, made on first use.
    private static string? _unknownUserHash;

    public async Task<Result<LoginResult>> LoginAsync(string? username, string? password, CancellationToken cancellationToken)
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

        var user = await users.FindAsync(username!, cancellationToken);
        var passwordMatches = hasher.Verify(user?.PasswordHash ?? HashForUnknownUser(), password!);
        if (user is null || !passwordMatches)
        {
            logger.LogWarning("Login rejected for {Username}: wrong username or password", username);
            return new Error(ErrorCodes.InvalidCredentials, "Invalid credentials");
        }

        var token = tokens.Issue(user.Username, user.Role);
        logger.LogInformation("Login accepted for {Username} ({Role})", user.Username, user.Role);
        return new LoginResult(token.AccessToken, token.ExpiresInS, user.Username, user.Role);
    }

    private string HashForUnknownUser() =>
        _unknownUserHash ??= hasher.Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
}
