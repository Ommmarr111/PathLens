namespace PathLens.Domain.Engine;

/// <summary>When a bundle value becomes a finding (Phase 2 Baseline §4.5 step 1). Every number is to be calibrated.</summary>
public sealed record RuleThresholds(
    double LatencyDeltaMs,
    double LossDeltaPct,
    double LinkDownLossPct,
    double UtilPct,
    double QdiscDropsPerS,
    double CpuDeltaPct,
    double ServerMsRatio,
    double OutsideDbDeltaMs,
    double DnsDeltaMs);
