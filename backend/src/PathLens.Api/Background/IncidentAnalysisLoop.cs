using Microsoft.Extensions.Options;
using PathLens.Application.Incidents;
using PathLens.Application.Options;

namespace PathLens.Api.Background;

/// <summary>
/// Runs <see cref="IncidentAnalysisService"/> at the detector's interval (BE-12). It is a loop of its own because a bundle
/// reads many traces and metrics, and the detector must not wait for it.
/// </summary>
public sealed class IncidentAnalysisLoop(
    IServiceScopeFactory scopes, TimeProvider timeProvider, IOptions<DetectionOptions> options, ILogger<IncidentAnalysisLoop> logger)
    : PeriodicLoop(scopes, timeProvider, logger, options.Value.Enabled, options.Value.Rules.Interval)
{
    protected override Task RunCycleAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IncidentAnalysisService>().RunCycleAsync(cancellationToken);
}
