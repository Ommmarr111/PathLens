namespace PathLens.Infrastructure.Prometheus;

/// <summary>One series of a range-selector result (<c>metric[15s]</c>): its labels and the stored samples, oldest first.</summary>
public sealed record PrometheusSeries(
    IReadOnlyDictionary<string, string> Labels, IReadOnlyList<(DateTimeOffset Timestamp, double Value)> Points);
