namespace PathLens.Domain.Metrics;

/// <summary>
/// One ICMP hop probe over the loss window (Metrics.md R1): <see cref="LossPct"/> is the share of
/// failed probes, so 100 means the probe failed for the whole window.
/// </summary>
public sealed record ProbeReading(double? LossPct, ValueStatus Status)
{
    public const double FailedForWholeWindowPct = 100d;

    /// <summary>Fresh = status <c>ok</c> with a real value. Only fresh signals decide a colour.</summary>
    public bool IsFresh => Status == ValueStatus.Ok && LossPct is double value && double.IsFinite(value);

    public bool FailedForWholeWindow => IsFresh && LossPct >= FailedForWholeWindowPct;
}
