namespace PathLens.Domain.Metrics;

/// <summary>Utilisation of one link direction, as returned by the API (already rounded).</summary>
public sealed record UtilReading(double? UtilPct, ValueStatus Status)
{
    /// <summary>Fresh = status <c>ok</c> with a real value. Only fresh signals decide a colour.</summary>
    public bool IsFresh => Status == ValueStatus.Ok && UtilPct is double value && double.IsFinite(value);
}
