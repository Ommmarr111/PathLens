using PathLens.Application.Links;
using PathLens.Domain.Metrics;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>LinkMetricsSnapshot</c>.</summary>
public sealed record LinkMetricsSnapshotDto(DateTimeOffset Time, int RateWindowS, int LossWindowS, IReadOnlyList<LinkMetricsDto> Links)
{
    public static LinkMetricsSnapshotDto Of(LinkMetricsSnapshot snapshot) => new(
        snapshot.Time,
        snapshot.RateWindowS,
        snapshot.LossWindowS,
        snapshot.Links.Select(l => new LinkMetricsDto(
            l.LinkId,
            l.CapacityMbps,
            l.MeasuredAt,
            l.Directions.Select(d => new DirectionDto(d.FromNode, d.ToNode, d.Bps, d.UtilPct, d.Status)).ToList(),
            l.UtilPctMax,
            l.Probes.Select(p => new ProbeDto(p.SrcIf, p.Dst, p.LossPct, p.LatencyMs, p.Status)).ToList(),
            l.QdiscDropsPerS,
            l.QdiscStatus)).ToList());
}

/// <summary>OpenAPI <c>LinkMetrics</c>.</summary>
public sealed record LinkMetricsDto(
    string LinkId,
    int CapacityMbps,
    string MeasuredAt,
    IReadOnlyList<DirectionDto> Directions,
    double? UtilPctMax,
    IReadOnlyList<ProbeDto> Probes,
    double? QdiscDropsPerS,
    ValueStatus QdiscStatus);

public sealed record DirectionDto(string FromNode, string ToNode, double? Bps, double? UtilPct, ValueStatus Status);

public sealed record ProbeDto(string SrcIf, string Dst, double? LossPct, double? LatencyMs, ValueStatus Status);
