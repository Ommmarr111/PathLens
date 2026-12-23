using PathLens.Domain.Metrics;

namespace PathLens.Domain.Evidence;

/// <summary>
/// Bundle <c>Signal</c>: one metric over the two windows. <see cref="Baseline"/> and <see cref="Current"/> are means over
/// the baseline and incident windows, <see cref="Max"/> the highest value in the incident window, rounded to 3 decimals.
/// </summary>
public sealed record Signal(double? Baseline, double? Current, double? Max, ValueStatus Status)
{
    public static Signal NotAvailable { get; } = new(null, null, null, ValueStatus.NotAvailable);

    public static Signal NoData { get; } = new(null, null, null, ValueStatus.NoData);

    /// <summary><c>ok</c> when both means are known, else <c>no_data</c> with the values that are known.</summary>
    public static Signal Of(double? baseline, double? current, double? max)
    {
        var (b, c, m) = (Clean(baseline), Clean(current), Clean(max));
        return new Signal(b, c, m, b is not null && c is not null ? ValueStatus.Ok : ValueStatus.NoData);
    }

    /// <summary>A value that is missing, NaN, infinite or negative is <c>null</c> (edge cases 4, 7); others are rounded.</summary>
    private static double? Clean(double? value) =>
        value is double v && double.IsFinite(v) && v >= 0 ? Rounding.Round3(v) : null;
}
