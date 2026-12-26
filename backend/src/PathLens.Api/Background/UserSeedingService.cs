using PathLens.Application.Auth;

namespace PathLens.Api.Background;

/// <summary>
/// At start-up, creates the initial admin and viewer when <c>app_user</c> is empty (P2 Baseline §4.8). Until it succeeds,
/// logins fail with <c>invalid_credentials</c> or 503.
/// </summary>
public sealed class UserSeedingService(IServiceScopeFactory scopes, ILogger<UserSeedingService> logger) : StartupTask(scopes, logger)
{
    protected override string Purpose => "create the initial users";

    protected override Task RunAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<UserSeeder>().SeedIfEmptyAsync(cancellationToken);
}
