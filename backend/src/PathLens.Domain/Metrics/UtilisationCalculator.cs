namespace PathLens.Domain.Metrics;

/// <summary>
/// Link utilisation for one direction (Baseline §4.3, Guidelines §8):
/// util_pct = bps ÷ (capacity_mbps × 1,000,000) × 100.
/// Not capped at 100. A missing, NaN, infinite or negative value gives <see cref="ValueStatus.NoData"/>.
/// Rounded to 3 decimals, away from zero.
/// </summary>
public static class UtilisationCalculator
{
    private const double BitsPerMegabit = 1_000_000d;

    public static (double? UtilPct, ValueStatus Status) Calculate(double? bps, int capacityMbps)
    {
        // Capacity > 0 is guaranteed by the platform schema (Baseline §6), so anything else is a bug.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacityMbps);

        if (bps is not double value || !double.IsFinite(value) || value < 0)
        {
            return (null, ValueStatus.NoData);
        }

        var utilPct = value / (capacityMbps * BitsPerMegabit) * 100d;

        return (Math.Round(utilPct, 3, MidpointRounding.AwayFromZero), ValueStatus.Ok);
    }
}
