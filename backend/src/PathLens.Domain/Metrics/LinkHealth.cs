namespace PathLens.Domain.Metrics;

/// <summary>Result for one link (OpenAPI <c>TopologyHealth.links[]</c>).</summary>
public sealed record LinkHealth(
    string LinkId,
    LinkHealthStatus Status,
    double? UtilPctMax,
    double? LossPctMax,
    IReadOnlyList<HealthReason> Reasons);
