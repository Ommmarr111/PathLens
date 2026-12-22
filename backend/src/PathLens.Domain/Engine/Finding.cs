using PathLens.Domain.Evidence;

namespace PathLens.Domain.Engine;

/// <summary>One bundle value that is out of normal for a candidate, with its score and the sentence that explains it.</summary>
public sealed record Finding(FindingType Type, CandidateKind Kind, string Id, double Score, string Pointer, string Observation);
