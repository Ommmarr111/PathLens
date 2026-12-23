namespace PathLens.Domain.Incidents;

/// <summary>The numbers of the static detector (<c>Detection:*</c>; Phase 2 Baseline §4.2).</summary>
public sealed record DetectionRules(
    TimeSpan Interval,
    TimeSpan Window,
    int OpenAfter,
    TimeSpan Hold,
    double SlowMs,
    double ErrorsPct);
