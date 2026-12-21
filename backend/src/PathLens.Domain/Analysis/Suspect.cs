using PathLens.Domain.Evidence;

namespace PathLens.Domain.Analysis;

/// <summary>Result <c>Suspect</c>: a candidate of the bundle with its rank, confidence and evidence.</summary>
public sealed record Suspect(
    int Rank,
    CandidateKind Kind,
    string Id,
    Layer Layer,
    double Confidence,
    IReadOnlyList<EvidenceRef> Evidence,
    string Explanation);
