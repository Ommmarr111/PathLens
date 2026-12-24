using Microsoft.Extensions.Options;
using PathLens.Application.Analysis;
using PathLens.Application.Incidents;
using PathLens.Application.Options;

namespace PathLens.Api.Background;

/// <summary>
/// Runs <see cref="AiAnalysisService"/> at the detector's interval (D-082), when <c>Analysis:AutoAnalyzers</c> has
/// <c>ai</c>. It is a loop of its own because the AI can take a minute to answer.
/// </summary>
public sealed class AiAnalysisLoop(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    IOptions<DetectionOptions> detection,
    IOptions<AnalysisOptions> analysis,
    ILogger<AiAnalysisLoop> logger)
    : PeriodicLoop(
        scopes,
        timeProvider,
        logger,
        detection.Value.Enabled && analysis.Value.AutoAnalyzerNames.Contains(AnalysisService.Ai),
        detection.Value.Rules.Interval)
{
    protected override Task RunCycleAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<AiAnalysisService>().RunCycleAsync(cancellationToken);
}
