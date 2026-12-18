using PathLens.Application.Auth;

namespace PathLens.Api.Background;

/// <summary>
/// At start-up, creates the initial admin and viewer when <c>app_user</c> is empty (P2 Baseline §4.8).
/// If the platform database is not reachable yet, it tries again every few seconds; the API keeps
/// running meanwhile (logins fail with <c>invalid_credentials</c> or 503 until it succeeds).
/// </summary>
public sealed class UserSeedingService(IServiceScopeFactory scopes, ILogger<UserSeedingService> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<UserSeeder>().SeedIfEmptyAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Could not create the initial users; trying again in {Seconds} s", RetryDelay.TotalSeconds);
            }

            await Task.Delay(RetryDelay, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }
}
