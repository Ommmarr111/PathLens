using PathLens.Domain.Incidents;

namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>incident.symptom</c>.</summary>
public sealed record Symptom(SymptomKind Kind, string Description);
