namespace PathLens.Domain.Metrics;

/// <summary>Result for one node (OpenAPI <c>TopologyHealth.nodes[]</c>).</summary>
public sealed record NodeHealth(string NodeId, NodeHealthStatus Status, IReadOnlyList<HealthReason> Reasons);
