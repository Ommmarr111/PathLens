namespace PathLens.Api.Background;

/// <summary>
/// Work that is done once at start-up in the platform database. If the database is not reachable yet, it tries again every
/// few seconds; the API keeps running meanwhile.
/// </summary>
public abstract class StartupTask(IServiceScopeFactory scopes, ILogger logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>What the task does, for the log: "Could not … ".</summary>
    protected abstract string Purpose { get; }

    protected abstract Task RunAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await RunAsync(scope.ServiceProvider, stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Could not {Purpose}; trying again in {Seconds} s", Purpose, RetryDelay.TotalSeconds);
            }

            await Task.Delay(RetryDelay, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }
}
