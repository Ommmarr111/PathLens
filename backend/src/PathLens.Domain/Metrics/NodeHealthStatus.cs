namespace PathLens.Domain.Metrics;

/// <summary>Map colour of a node (OpenAPI <c>TopologyHealth.nodes[].status</c>).</summary>
public enum NodeHealthStatus
{
    Reachable,
    Unreachable,
    Unknown,
}
