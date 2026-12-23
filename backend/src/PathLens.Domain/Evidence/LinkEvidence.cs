namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>LinkEvidence</c>. <see cref="MeasuredAt"/> is the link's a-end router interface.</summary>
public sealed record LinkEvidence(
    string LinkId,
    int CapacityMbps,
    string MeasuredAt,
    LinkHealthSummary Health,
    IReadOnlyList<DirectionEvidence> Utilisation,
    IReadOnlyList<ProbeEvidence> Probes,
    Signal QdiscDropsPerS);
