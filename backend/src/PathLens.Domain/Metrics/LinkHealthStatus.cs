namespace PathLens.Domain.Metrics;

/// <summary>Map colour of a link (OpenAPI <c>TopologyHealth.links[].status</c>).</summary>
public enum LinkHealthStatus
{
    Ok,
    Warning,
    Critical,
    Unknown,
}
