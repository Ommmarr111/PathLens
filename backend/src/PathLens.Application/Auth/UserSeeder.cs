using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;

namespace PathLens.Application.Auth;

/// <summary>
/// Creates one admin and one viewer from <c>Auth:InitialAdmin:*</c> and <c>Auth:InitialViewer:*</c>,
/// only when <c>app_user</c> is empty (P2 Baseline §4.8). No user-management endpoints in Phase 2.
/// </summary>
public sealed class UserSeeder(
    IUserRepository users,
    IPasswordHasher hasher,
    IOptions<AuthOptions> options,
    ILogger<UserSeeder> logger)
{
    /// <returns><c>true</c> if the users were created, <c>false</c> if the table already had users.</returns>
    public async Task<bool> SeedIfEmptyAsync(CancellationToken cancellationToken)
    {
        if (await users.AnyAsync(cancellationToken))
        {
            return false;
        }

        var auth = options.Value;
        await users.AddAsync(
            [
                new UserAccount(auth.InitialAdmin.Username!, hasher.Hash(auth.InitialAdmin.Password!), Roles.Admin),
                new UserAccount(auth.InitialViewer.Username!, hasher.Hash(auth.InitialViewer.Password!), Roles.Viewer),
            ],
            cancellationToken);

        logger.LogInformation(
            "Created the initial users {Admin} (admin) and {Viewer} (viewer)", auth.InitialAdmin.Username, auth.InitialViewer.Username);
        return true;
    }
}
