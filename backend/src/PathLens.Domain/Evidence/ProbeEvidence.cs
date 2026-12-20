namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>LinkEvidence.probes[]</c>: one ICMP hop probe.</summary>
public sealed record ProbeEvidence(string SrcIf, string Dst, Signal LossPct, Signal LatencyMs);
