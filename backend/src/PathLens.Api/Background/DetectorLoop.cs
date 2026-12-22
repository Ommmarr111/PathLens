using Microsoft.Extensions.Options;
using PathLens.Application.Incidents;
using PathLens.Application.Options;

namespace PathLens.Api.Background;

/// <summary>Runs <see cref="DetectionService"/> every <c>Detection:IntervalSeconds</c> (BE-12).</summary>
public sealed class DetectorLoop(
    IServiceScopeFactory scopes, TimeProvider timeProvider, IOptions<DetectionOptions> options, ILogger<DetectorLoop> logger)
    : PeriodicLoop(scopes, timeProvider, logger, options.Value.Enabled, options.Value.Rules.Interval)
{
    protected override Task RunCycleAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<DetectionService>().RunCycleAsync(cancellationToken);
}
