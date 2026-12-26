using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;

namespace PathLens.Application.Abstractions;

/// <summary>Reads and writes <c>incident</c> (Phase 2 Baseline §4.1; Guidelines Phase 2 Addendum §4).</summary>
public interface IIncidentRepository
{
    Task<Incident?> FindOpenAsync(string service, CancellationToken cancellationToken);

    /// <summary>Stores a new open incident. False when the service already has one (the database allows one).</summary>
    Task<bool> OpenAsync(Incident incident, CancellationToken cancellationToken);

    /// <summary>Changes the symptom of an open incident, unless its evidence bundle is already stored.</summary>
    Task<bool> ChangeSymptomAsync(string incidentId, Symptom symptom, CancellationToken cancellationToken);

    /// <summary>Resolves an open incident. False when it was not open.</summary>
    Task<bool> ResolveAsync(string incidentId, DateTimeOffset resolvedAt, CancellationToken cancellationToken);

    /// <summary>Incidents opened at or after <paramref name="openedFrom"/> that have no evidence bundle, oldest first.</summary>
    Task<IReadOnlyList<Incident>> ListWithoutEvidenceAsync(DateTimeOffset openedFrom, CancellationToken cancellationToken);

    /// <summary>
    /// Incidents of the service opened before <paramref name="openedBefore"/> that were still open at
    /// <paramref name="openFrom"/> or later, oldest first.
    /// </summary>
    Task<IReadOnlyList<Incident>> ListEarlierAsync(
        string service, DateTimeOffset openFrom, DateTimeOffset openedBefore, CancellationToken cancellationToken);

    /// <summary>The newest <paramref name="limit"/> incidents opened in [start, end], newest first.</summary>
    Task<IReadOnlyList<IncidentSummary>> ListAsync(
        IncidentStatus? status, DateTimeOffset start, DateTimeOffset end, int limit, CancellationToken cancellationToken);

    /// <summary>One incident, or <c>null</c>.</summary>
    Task<IncidentSummary?> FindAsync(string incidentId, CancellationToken cancellationToken);

    /// <summary><c>resolved_at − opened_at</c> of every incident of the service resolved in [start, end].</summary>
    Task<IReadOnlyList<TimeSpan>> ListResolutionTimesAsync(
        string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);

    /// <summary>How many incidents of the service were opened in [start, end].</summary>
    Task<int> CountOpenedAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);

    /// <summary>How many incidents of the service were open at that time (resolved later, or not yet).</summary>
    Task<int> CountOpenAtAsync(string service, DateTimeOffset time, CancellationToken cancellationToken);
}

/// <summary>An incident with the top suspect of its latest valid <c>rules</c> analysis (OpenAPI v1.1 <c>Incident</c>).</summary>
public sealed record IncidentSummary(Incident Incident, TopSuspect? TopSuspect, bool EvidenceReady);

/// <summary>OpenAPI v1.1 <c>TopSuspect</c>.</summary>
public sealed record TopSuspect(AnalyzerKind AnalyzerKind, CandidateKind Kind, string Id, Layer Layer, double Confidence);
