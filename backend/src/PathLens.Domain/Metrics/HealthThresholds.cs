namespace PathLens.Domain.Metrics;

/// <summary>
/// Map-colour thresholds in percent (Baseline §4.3). The values come from the
/// <c>TopologyHealth:*</c> options (Guidelines §8, §10), never from constants.
/// The warning loss rule (loss &gt; 0) is fixed by the Baseline and is not a setting.
/// </summary>
public sealed record HealthThresholds
{
    public HealthThresholds(double warningUtilPct, double criticalUtilPct, double criticalLossPct)
    {
        ThrowIfNotPercent(warningUtilPct, nameof(warningUtilPct));
        ThrowIfNotPercent(criticalUtilPct, nameof(criticalUtilPct));
        ThrowIfNotPercent(criticalLossPct, nameof(criticalLossPct));

        if (warningUtilPct >= criticalUtilPct)
        {
            throw new ArgumentException("The warning utilisation threshold must be lower than the critical one.");
        }

        WarningUtilPct = warningUtilPct;
        CriticalUtilPct = criticalUtilPct;
        CriticalLossPct = criticalLossPct;
    }

    public double WarningUtilPct { get; }

    public double CriticalUtilPct { get; }

    public double CriticalLossPct { get; }

    private static void ThrowIfNotPercent(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0 || value > 100)
        {
            throw new ArgumentOutOfRangeException(name, value, "A threshold must be between 0 and 100.");
        }
    }
}
