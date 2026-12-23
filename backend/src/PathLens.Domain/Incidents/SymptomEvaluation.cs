using PathLens.Domain.Evidence;

namespace PathLens.Domain.Incidents;

/// <summary>
/// What the detector saw at one evaluation. <see cref="Known"/> is false when the window had too few probes to judge;
/// then <see cref="Symptom"/> is null and the evaluation neither opens nor resolves an incident.
/// </summary>
public sealed record SymptomEvaluation(DateTimeOffset At, bool Known, Symptom? Symptom);
