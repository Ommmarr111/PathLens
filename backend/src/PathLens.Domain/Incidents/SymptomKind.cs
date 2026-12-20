namespace PathLens.Domain.Incidents;

/// <summary>What the user of the service sees (Phase 2 Baseline §4.2; bundle <c>incident.symptom.kind</c>).</summary>
public enum SymptomKind
{
    Slow,
    Errors,
    Unavailable,
}
