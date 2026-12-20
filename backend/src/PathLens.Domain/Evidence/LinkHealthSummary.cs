using PathLens.Domain.Metrics;

namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>LinkEvidence.health</c>: the map colour at <c>created_at</c>. Display only, not a verdict.</summary>
public sealed record LinkHealthSummary(LinkHealthStatus Status, IReadOnlyList<HealthReason> Reasons);
