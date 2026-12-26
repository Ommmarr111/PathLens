using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Analysis;
using PathLens.Application.Evidence;
using PathLens.Application.Options;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;

namespace PathLens.Application.Incidents;

/// <summary>
/// The automatic part of the analysis flow (BE-12; Phase 2 Baseline §4.3): <c>Analysis:DelaySeconds</c> after an incident
/// opened, or when it resolves if that is earlier, build and store its evidence bundle, then run
/// <c>Analysis:AutoAnalyzers</c> on it, except <c>ai</c>: that is <see cref="AiAnalysisService"/>. A failed build is tried again in the next cycle; a failed analyzer never stops
/// the others and can be run again with <c>POST /api/analysis</c>.
/// </summary>
public sealed class IncidentAnalysisService(
    IIncidentRepository incidents,
    EvidenceBuilder builder,
    IEvidenceRepository evidence,
    AnalysisService analysis,
    ITopologyRepository topology,
    IOptions<AnalysisOptions> analysisOptions,
    TimeProvider timeProvider,
    ILogger<IncidentAnalysisService> logger)
{
    /// <summary>
    /// Older incidents get no bundle any more: the incident window ends at the build time, so a late bundle would mostly
    /// show the time after the fault.
    /// </summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    /// <summary>Handles every incident that is due and returns the IDs that got a bundle.</summary>
    public async Task<IReadOnlyList<string>> RunCycleAsync(CancellationToken cancellationToken)
    {
        var options = analysisOptions.Value;
        var now = timeProvider.GetUtcNow();
        var waiting = await incidents.ListWithoutEvidenceAsync(now - MaxAge, cancellationToken);
        var watched = (await topology.GetMonitoringAsync(cancellationToken))?.Service;
        var done = new List<string>();
        // Evidence is built on the stored topology, so an incident from another network gets none.
        foreach (var incident in waiting.Where(i => i.AffectedService == watched).Where(i => i.Status == IncidentStatus.Resolved || i.OpenedAt.AddSeconds(options.DelaySeconds) <= now))
        {
            var built = await builder.BuildAsync(
                new BundleIncident(incident.IncidentId, incident.OpenedAt, incident.AffectedService, incident.Symptom), cancellationToken);
            if (!built.IsSuccess)
            {
                logger.LogWarning("No evidence bundle for {IncidentId}: {Code} {Detail}", incident.IncidentId, built.Error.Code, built.Error.Detail);
                continue;
            }

            await evidence.SaveAsync(built.Value, cancellationToken);
            done.Add(incident.IncidentId);
            logger.LogInformation("Evidence bundle {BundleId} stored", built.Value.BundleId);
            await AnalyzeAsync(incident.IncidentId, options.AutoAnalyzerNames.Where(a => a != AnalysisService.Ai), cancellationToken);
        }

        return done;
    }

    private async Task AnalyzeAsync(string incidentId, IEnumerable<string> analyzers, CancellationToken cancellationToken)
    {
        foreach (var analyzer in analyzers)
        {
            try
            {
                var result = await analysis.RunAsync(incidentId, analyzer, cancellationToken);
                if (result.IsSuccess)
                {
                    logger.LogInformation("Analysis {AnalysisId} stored", result.Value.AnalysisId);
                }
                else
                {
                    logger.LogWarning("Analyzer {Analyzer} gave no answer for {IncidentId}: {Code} {Detail}", analyzer, incidentId, result.Error.Code, result.Error.Detail);
                }
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(e, "Analyzer {Analyzer} failed for {IncidentId}", analyzer, incidentId);
            }
        }
    }
}
