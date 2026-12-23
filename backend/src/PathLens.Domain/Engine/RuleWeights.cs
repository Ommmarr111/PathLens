namespace PathLens.Domain.Engine;

/// <summary>How much each kind of finding adds to a candidate's score (Phase 2 Baseline §4.5 step 3).</summary>
public sealed record RuleWeights(
    double Latency,
    double Loss,
    double LinkDown,
    double Utilisation,
    double QdiscDrops,
    double NodeDown,
    double Unreachable,
    double Cpu,
    double DbTime,
    double DnsFailed,
    double DnsTime);
