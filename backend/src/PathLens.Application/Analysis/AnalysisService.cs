using System.Text.RegularExpressions;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Domain.Engine;

namespace PathLens.Application.Analysis;

/// <summary>
/// <c>POST /api/analysis</c> (BE-17; Phase 2 Baseline §4.3; OpenAPI v1.1 <c>runAnalysis</c>): runs an analyzer on the
/// stored bundle of an incident and stores the answer. Order of checks: the body (400), the incident (404
/// <c>unknown_incident</c>), the bundle (409 <c>evidence_not_ready</c>). <c>rules</c> runs the engine in-process;
/// <c>ai</c> asks the AI Analysis Service and stores its answer also when it is invalid. When the service gives no answer
/// (503, 504 or 502), nothing is stored.
/// </summary>
public sealed partial class AnalysisService(
    IEvidenceRepository evidence,
    IAnalysisRepository analyses,
    IAiAnalyzer ai,
    RuleOptions rules,
    TimeProvider timeProvider)
{
    public const string Rules = "rules";
    public const string Ai = "ai";

    public async Task<Result<StoredAnalysis>> RunAsync(string? incidentId, string? analyzer, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (incidentId is null || !IncidentIdPattern().IsMatch(incidentId))
        {
            errors["incident_id"] = ["is required and must match ^[A-Za-z0-9._-]{1,64}$"];
        }

        if (analyzer is not (Rules or Ai))
        {
            errors["analyzer"] = ["must be rules or ai"];
        }

        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        var found = await evidence.FindByIncidentAsync(incidentId!, cancellationToken);
        if (!found.IncidentExists)
        {
            return new Error(ErrorCodes.UnknownIncident, "Incident not found", $"Incident '{incidentId}' does not exist.");
        }

        if (found.Bundle is not { } bundle)
        {
            return new Error(ErrorCodes.EvidenceNotReady, "Evidence not ready", $"Incident '{incidentId}' has no evidence bundle yet.");
        }

        if (analyzer == Ai)
        {
            return await analyses.AddAiAsync(incidentId!, bundle.BundleId, await ai.AnalyzeAsync(bundle, cancellationToken), cancellationToken);
        }

        // The engine is pure: the clock and the duration are measured here.
        var started = timeProvider.GetTimestamp();
        var result = RuleEngine.Analyze(bundle, rules, timeProvider.GetUtcNow());
        var durationMs = Math.Round(timeProvider.GetElapsedTime(started).TotalMilliseconds, 3, MidpointRounding.AwayFromZero);

        return await analyses.AddValidAsync(incidentId!, result with { DurationMs = durationMs }, cancellationToken);
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex IncidentIdPattern();
}
