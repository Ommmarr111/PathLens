namespace PathLens.Domain.Incidents;

/// <summary>What the user of the service sees (Phase 2 Baseline §4.2; bundle <c>incident.symptom.kind</c>), from mild to worst.</summary>
public enum SymptomKind
{
    Slow,
    Errors,
    Unavailable,
}
