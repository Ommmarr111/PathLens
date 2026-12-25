namespace PathLens.Domain.Engine;

/// <summary>
/// When a bundle value becomes a finding (Phase 2 Baseline §4.5 step 1). A ping over a link is slow when it rose by at least
/// <see cref="LatencyDeltaMs"/> and by at least <see cref="LatencyDeltaRatio"/> of its normal time, so a long line needs more
/// than a short cable (D-089).
/// </summary>
public sealed record RuleThresholds(
    double LatencyDeltaMs,
    double LatencyDeltaRatio,
    double LossDeltaPct,
    double LinkDownLossPct,
    double UtilPct,
    double QdiscDropsPerS,
    double CpuDeltaPct,
    double ServerMsRatio,
    double OutsideDbDeltaMs,
    double DnsDeltaMs);
