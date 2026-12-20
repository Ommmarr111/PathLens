namespace PathLens.Application.Abstractions;

/// <summary>
/// Reads one catalogue metric over a time window, for several targets (Phase 2 Baseline §4.4: Signal values). Targets
/// are role → value pairs as for <see cref="IMetricsReader"/>. Prometheus failing is an exception.
/// </summary>
public interface IWindowMetricsReader
{
    /// <summary>One reading per target, in the same order as <paramref name="targets"/>.</summary>
    Task<WindowReadResult> ReadWindowAsync(
        string canonical,
        IReadOnlyList<IReadOnlyDictionary<string, string>> targets,
        DateTimeOffset start,
        DateTimeOffset end,
        CancellationToken cancellationToken);
}

/// <summary><see cref="Available"/> is false when the catalogue has no PromQL for the metric (<c>not_available</c>).</summary>
public sealed record WindowReadResult(bool Available, IReadOnlyList<WindowReading> Readings);

/// <summary>
/// The mean and the highest value of the metric in the window, and the share of the window (0 to 1) that had a value.
/// Mean and max are <c>null</c> when the window had no value.
/// </summary>
public sealed record WindowReading(double? Mean, double? Max, double PresentShare)
{
    public static WindowReading None { get; } = new(null, null, 0);
}
