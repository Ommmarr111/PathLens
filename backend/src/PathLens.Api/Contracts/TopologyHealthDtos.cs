using PathLens.Application.Topology;
using PathLens.Domain.Metrics;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>TopologyHealth</c>.</summary>
public sealed record TopologyHealthDto(DateTimeOffset Time, IReadOnlyList<LinkHealthDto> Links, IReadOnlyList<NodeHealthDto> Nodes)
{
    public static TopologyHealthDto Of(TopologyHealthReport report) => new(
        report.Time,
        report.Links.Select(l => new LinkHealthDto(l.LinkId, l.Status, l.UtilPctMax, l.LossPctMax, l.Reasons)).ToList(),
        report.Nodes.Select(n => new NodeHealthDto(n.NodeId, n.Status, n.Reasons)).ToList());
}

public sealed record LinkHealthDto(
    string LinkId, LinkHealthStatus Status, double? UtilPctMax, double? LossPctMax, IReadOnlyList<HealthReason> Reasons);

public sealed record NodeHealthDto(string NodeId, NodeHealthStatus Status, IReadOnlyList<HealthReason> Reasons);
