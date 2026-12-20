using PathLens.Domain.Metrics;

namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>NodeEvidence.reachability</c>: the node colour at <c>created_at</c>.</summary>
public sealed record Reachability(NodeHealthStatus Status, IReadOnlyList<HealthReason> Reasons);
