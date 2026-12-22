namespace PathLens.Api.Background;

/// <summary>
/// Runs one cycle of an Application service every interval (Guidelines Phase 2 Addendum §7). Cycles never overlap: a slow
/// cycle makes the timer skip. Each cycle has its own scope and its own error handling, so a cycle that fails (Prometheus
/// or the database down) is logged and the next one runs as usual. A repeated failure is logged once, until it is over.
/// </summary>
public abstract class PeriodicLoop(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger logger, bool enabled, TimeSpan interval) : BackgroundService
{
    protected abstract Task RunCycleAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!enabled)
        {
            logger.LogInformation("Switched off (Detection:Enabled is false)");
            return;
        }

        var failing = false;
        using var timer = new PeriodicTimer(interval, timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await RunCycleAsync(scope.ServiceProvider, stoppingToken);
                    if (failing)
                    {
                        logger.LogInformation("Working again");
                        failing = false;
                    }
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.Log(failing ? LogLevel.Debug : LogLevel.Warning, e, "Cycle failed; trying again every {Seconds} s", interval.TotalSeconds);
                    failing = true;
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }
}
