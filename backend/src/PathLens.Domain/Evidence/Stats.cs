namespace PathLens.Domain.Evidence;

/// <summary>
/// Bundle <c>Stats</c>: count, records whose span status is ERROR, and nearest-rank p50, p95 and max, rounded to 3 decimals.
/// With no values every number is <c>null</c>.
/// </summary>
public sealed record Stats(int Count, int ErrorCount, double? P50, double? P95, double? Max)
{
    public static Stats Empty { get; } = new(0, 0, null, null, null);

    public static Stats Of(IReadOnlyCollection<(double Value, bool IsError)> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return Empty;
        }

        var sorted = values.Select(v => v.Value).Order().ToArray();
        return new Stats(
            sorted.Length,
            values.Count(v => v.IsError),
            Rounding.Round3(NearestRank(sorted, 50)),
            Rounding.Round3(NearestRank(sorted, 95)),
            Rounding.Round3(sorted[^1]));
    }

    /// <summary>Nearest-rank percentile: the value at rank ceil(p / 100 × n), counted from 1.</summary>
    private static double NearestRank(double[] sorted, int percentile)
    {
        var rank = (int)Math.Ceiling(percentile / 100d * sorted.Length);
        return sorted[Math.Clamp(rank, 1, sorted.Length) - 1];
    }
}
