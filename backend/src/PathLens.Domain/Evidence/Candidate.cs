namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>Candidate</c>: a component an analyzer may name as a suspect. A link is always layer network.</summary>
public sealed record Candidate(CandidateKind Kind, string Id, Layer Layer);
