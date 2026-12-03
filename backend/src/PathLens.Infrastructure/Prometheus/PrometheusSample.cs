namespace PathLens.Infrastructure.Prometheus;

/// <summary>One series of an instant-query result: its labels, the sample time and the value.</summary>
public sealed record PrometheusSample(IReadOnlyDictionary<string, string> Labels, DateTimeOffset Timestamp, double Value);
