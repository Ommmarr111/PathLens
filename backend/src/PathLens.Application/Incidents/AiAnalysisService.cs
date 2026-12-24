using Microsoft.Extensions.Logging;
using PathLens.Application.Abstractions;
using PathLens.Application.Analysis;

namespace PathLens.Application.Incidents;

/// <summary>
/// The AI part of the automatic analysis (D-082; Phase 2 Baseline §4.3): asks the AI Analysis Service about every stored
/// bundle that has no AI answer yet. It is apart from <see cref="IncidentAnalysisService"/> because one answer can take a
/// minute, and the bundle of the next incident must not wait for it. No answer (busy, down, slow) is tried again after
/// <see cref="AiRetries.Pauses"/>. A wrong answer is an answer: it is stored and never asked for again.
/// </summary>
public sealed class AiAnalysisService(
    IAnalysisRepository analyses,
    AnalysisService analysis,
    AiRetries retries,
    TimeProvider timeProvider,
    ILogger<AiAnalysisService> logger)
{
    /// <summary>Older bundles are left alone, also after a restart. An admin can still run the AI on them.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    public async Task RunCycleAsync(CancellationToken cancellationToken)
    {
        var waiting = await analyses.ListWithoutAiAsync(timeProvider.GetUtcNow() - MaxAge, cancellationToken);
        retries.Keep(waiting);
        foreach (var incidentId in waiting.Where(id => retries.MayAsk(id, timeProvider.GetUtcNow())))
        {
            try
            {
                var result = await analysis.RunAsync(incidentId, AnalysisService.Ai, cancellationToken);
                if (result.IsSuccess)
                {
                    logger.LogInformation("Analysis {AnalysisId} stored", result.Value.AnalysisId);
                }
                else
                {
                    LogNoAnswer(null, incidentId, $"{result.Error.Code} {result.Error.Detail}");
                }
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                LogNoAnswer(e is IUpstreamFailure ? null : e, incidentId, e.Message);
            }
        }
    }

    private void LogNoAnswer(Exception? exception, string incidentId, string reason)
    {
        if (retries.Failed(incidentId, timeProvider.GetUtcNow()) is { } pause)
        {
            logger.LogWarning(exception, "No AI answer for {IncidentId}: {Reason} Trying again in {Minutes} min", incidentId, reason, pause.TotalMinutes);
        }
        else
        {
            logger.LogWarning(exception, "No AI answer for {IncidentId}: {Reason} That was the last try; an admin can run it", incidentId, reason);
        }
    }
}
