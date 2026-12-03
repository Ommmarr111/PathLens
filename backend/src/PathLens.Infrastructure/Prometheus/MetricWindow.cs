namespace PathLens.Infrastructure.Prometheus;

/// <summary>Which configured window a catalogue template uses (D-020).</summary>
public enum MetricWindow
{
    /// <summary>Instant value, no window.</summary>
    None,

    /// <summary><c>Metrics:RateWindowSeconds</c>.</summary>
    Rate,

    /// <summary><c>Metrics:LossWindowSeconds</c>.</summary>
    Loss,
}
