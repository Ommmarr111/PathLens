namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>LinkEvidence.utilisation[]</c>: one direction of a link.</summary>
public sealed record DirectionEvidence(string FromNode, string ToNode, Signal UtilPct);
