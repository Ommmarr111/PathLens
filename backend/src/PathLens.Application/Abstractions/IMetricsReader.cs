namespace PathLens.Application.Abstractions;

/// <summary>
/// Reads one catalogue metric from Prometheus for several targets (Baseline §7.1). A target is a
/// set of role → value pairs, for example <c>node=R1, device=eth0</c> or <c>src_if=R1:eth0, dst=R2</c>;
/// values come only from the platform database. Prometheus failing is an exception (edge case 3).
/// </summary>
public interface IMetricsReader
{
    /// <summary>One reading per target, in the same order as <paramref name="targets"/>.</summary>
    Task<MetricReadResult> ReadAsync(
        string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken);
}

/// <summary>
/// <see cref="Available"/> is false when the catalogue has no PromQL for the metric yet (<c>not_available</c>).
/// <see cref="ScrapeIntervalSeconds"/> is the metric's scrape interval, for the stale check.
/// </summary>
public sealed record MetricReadResult(bool Available, int ScrapeIntervalSeconds, IReadOnlyList<MetricReading> Readings);

/// <summary>The value and the time of the newest sample, or nulls when Prometheus has no series for the target.</summary>
public sealed record MetricReading(double? Value, DateTimeOffset? SampleTime);
