using PathLens.Domain.Metrics;

namespace PathLens.Application.Links;

/// <summary>OpenAPI <c>LinkMetricsSnapshot</c>.</summary>
public sealed record LinkMetricsSnapshot(DateTimeOffset Time, int RateWindowS, int LossWindowS, IReadOnlyList<LinkMetricsEntry> Links);

/// <summary>OpenAPI <c>LinkMetrics</c>. Measured at the link's <c>a</c> end (Baseline §4.3).</summary>
public sealed record LinkMetricsEntry(
    string LinkId,
    int CapacityMbps,
    string MeasuredAt,
    IReadOnlyList<DirectionMetrics> Directions,
    double? UtilPctMax,
    IReadOnlyList<ProbeMetrics> Probes,
    double? QdiscDropsPerS,
    ValueStatus QdiscStatus);

/// <summary>One direction: a→b is the a end's transmit counter, b→a its receive counter.</summary>
public sealed record DirectionMetrics(string FromNode, string ToNode, double? Bps, double? UtilPct, ValueStatus Status);

/// <summary>One hop probe. <see cref="Status"/> is the loss series' status (D-023).</summary>
public sealed record ProbeMetrics(string SrcIf, string Dst, double? LossPct, double? LatencyMs, ValueStatus Status);
