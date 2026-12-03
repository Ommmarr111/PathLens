using PathLens.Domain.Topology;
using PathLens.Domain.Traces;

namespace PathLens.Application.Health;

/// <summary>The content of <c>GET /api/health</c> (OpenAPI <c>Health</c>).</summary>
public sealed record HealthReport(
    HealthStatus Status,
    DateTimeOffset Time,
    ComponentStatus PlatformDb,
    ComponentStatus Prometheus,
    ComponentStatus Tempo,
    ServerMsSource ServerTimeSourceActive,
    ComponentStatus ServerTimeSourceStatus,
    TopologyMeta? Topology);
