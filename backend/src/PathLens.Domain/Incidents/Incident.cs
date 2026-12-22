using PathLens.Domain.Evidence;

namespace PathLens.Domain.Incidents;

/// <summary>One incident of a service (Phase 2 Baseline §4.1). <see cref="ResolvedAt"/> is null while open.</summary>
public sealed record Incident(
    string IncidentId,
    string AffectedService,
    Symptom Symptom,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ResolvedAt,
    DetectorInfo Detector)
{
    public IncidentStatus Status => ResolvedAt is null ? IncidentStatus.Open : IncidentStatus.Resolved;

    /// <summary>A new open incident; the ID is the opening time (one service cannot open two in the same second).</summary>
    public static Incident Open(string affectedService, Symptom symptom, DateTimeOffset openedAt) => new(
        $"inc-{openedAt.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}", affectedService, symptom, openedAt, null, DetectorInfo.Static);
}
