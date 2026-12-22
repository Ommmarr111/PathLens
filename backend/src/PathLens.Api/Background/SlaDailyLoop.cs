using Microsoft.Extensions.Options;
using PathLens.Application.Options;
using PathLens.Application.Reports;

namespace PathLens.Api.Background;

/// <summary>
/// Runs <see cref="SlaDailyService"/> every minute (BE-19). A cycle without a missing day is one small query, so a new day is
/// stored soon after it ends and after a start-up, and a failed cycle is tried again.
/// </summary>
public sealed class SlaDailyLoop(
    IServiceScopeFactory scopes, TimeProvider timeProvider, IOptions<SlaOptions> options, ILogger<SlaDailyLoop> logger)
    : PeriodicLoop(scopes, timeProvider, logger, options.Value.DailyEnabled, TimeSpan.FromMinutes(1))
{
    protected override Task RunCycleAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<SlaDailyService>().RunCycleAsync(cancellationToken);
}
