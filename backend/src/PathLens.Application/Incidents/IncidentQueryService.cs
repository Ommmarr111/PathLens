using System.Text.RegularExpressions;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Domain.Analysis;
using PathLens.Domain.Incidents;

namespace PathLens.Application.Incidents;

/// <summary>The <c>GET /api/incidents</c> endpoints (BE-12; OpenAPI v1.1 tag <c>incidents</c>; Phase 2 Baseline §5).</summary>
public sealed partial class IncidentQueryService(
    IIncidentRepository incidents, IEvidenceRepository evidence, IAnalysisRepository analyses, TimeProvider timeProvider)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;
    public static readonly TimeSpan DefaultRange = TimeSpan.FromHours(24);
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(92);

    public async Task<Result<IncidentPage>> ListAsync(
        string? status, DateTimeOffset? start, DateTimeOffset? end, int? limit, CancellationToken cancellationToken)
    {
        IncidentStatus? wanted = status switch
        {
            "open" => IncidentStatus.Open,
            "resolved" => IncidentStatus.Resolved,
            _ => null,
        };
        if (status is not null && wanted is null)
        {
            return Error.Validation(new Dictionary<string, string[]> { ["status"] = ["must be open or resolved"] });
        }

        var max = limit ?? DefaultLimit;
        if (max is < 1 or > MaxLimit)
        {
            return Error.Validation(new Dictionary<string, string[]> { ["limit"] = [$"must be between 1 and {MaxLimit}"] });
        }

        if (start.HasValue != end.HasValue)
        {
            return InvalidRange("Give both start and end, or neither.");
        }

        var to = end ?? timeProvider.GetUtcNow();
        var from = start ?? to - DefaultRange;
        if (to <= from)
        {
            return InvalidRange("end must be after start.");
        }

        if (to - from > MaxRange)
        {
            return InvalidRange($"The range can be at most {MaxRange.TotalDays:0} days.");
        }

        // One more than asked tells whether there is more.
        var found = await incidents.ListAsync(wanted, from, to, max + 1, cancellationToken);
        return new IncidentPage(found.Take(max).ToList(), found.Count > max);
    }

    public async Task<Result<IncidentDetail>> GetAsync(string? incidentId, CancellationToken cancellationToken)
    {
        if (BadId(incidentId) is { } error)
        {
            return error;
        }

        if (await incidents.FindAsync(incidentId!, cancellationToken) is not { } summary)
        {
            return Unknown(incidentId!);
        }

        var stored = await analyses.ListAsync(incidentId!, cancellationToken);
        return new IncidentDetail(
            summary,
            stored.LastOrDefault(a => a.AnalyzerKind == AnalyzerKind.Rules),
            stored.LastOrDefault(a => a.AnalyzerKind == AnalyzerKind.Ai));
    }

    /// <summary>The stored bundle's JSON, as the analyzers got it.</summary>
    public async Task<Result<string>> GetEvidenceAsync(string? incidentId, CancellationToken cancellationToken)
    {
        if (BadId(incidentId) is { } error)
        {
            return error;
        }

        var found = await evidence.FindByIncidentAsync(incidentId!, cancellationToken);
        if (!found.IncidentExists)
        {
            return Unknown(incidentId!);
        }

        return found.Body is { } body
            ? body
            : new Error(ErrorCodes.EvidenceNotReady, "Evidence not ready", $"Incident '{incidentId}' has no evidence bundle yet.");
    }

    public async Task<Result<IReadOnlyList<StoredAnalysis>>> ListAnalysesAsync(string? incidentId, CancellationToken cancellationToken)
    {
        if (BadId(incidentId) is { } error)
        {
            return error;
        }

        return await incidents.FindAsync(incidentId!, cancellationToken) is null
            ? Unknown(incidentId!)
            : Result<IReadOnlyList<StoredAnalysis>>.Success(await analyses.ListAsync(incidentId!, cancellationToken));
    }

    private static Error? BadId(string? incidentId) => incidentId is not null && IncidentIdPattern().IsMatch(incidentId)
        ? null
        : Error.Validation(new Dictionary<string, string[]> { ["incident_id"] = ["must match ^[A-Za-z0-9._-]{1,64}$"] });

    private static Error Unknown(string incidentId) =>
        new(ErrorCodes.UnknownIncident, "Incident not found", $"Incident '{incidentId}' does not exist.");

    private static Error InvalidRange(string detail) => new(ErrorCodes.InvalidTimeRange, "Invalid time range", detail);

    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex IncidentIdPattern();
}

/// <summary>OpenAPI v1.1 <c>IncidentList</c>.</summary>
public sealed record IncidentPage(IReadOnlyList<IncidentSummary> Incidents, bool Truncated);

/// <summary>OpenAPI v1.1 <c>IncidentDetail</c>: the incident with the latest analysis of each analyzer.</summary>
public sealed record IncidentDetail(IncidentSummary Summary, StoredAnalysis? LatestRules, StoredAnalysis? LatestAi);
