using PathLens.Application.Health;
using PathLens.Domain.Topology;
using PathLens.Domain.Traces;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>Health</c>.</summary>
public sealed record HealthDto(HealthStatus Status, DateTimeOffset Time, HealthComponentsDto Components, TopologyMetaDto? Topology)
{
    public static HealthDto Of(HealthReport report) => new(
        report.Status,
        report.Time,
        new HealthComponentsDto(
            report.PlatformDb,
            report.Prometheus,
            report.Tempo,
            new ServerTimeSourceDto(report.ServerTimeSourceActive, report.ServerTimeSourceStatus)),
        report.Topology is { } meta ? TopologyMetaDto.Of(meta) : null);
}

public sealed record HealthComponentsDto(
    ComponentStatus PlatformDb,
    ComponentStatus Prometheus,
    ComponentStatus Tempo,
    ServerTimeSourceDto ServerTimeSource);

public sealed record ServerTimeSourceDto(ServerMsSource Active, ComponentStatus Status);

/// <summary>OpenAPI <c>TopologyMeta</c>.</summary>
public sealed record TopologyMetaDto(string? VersionLabel, string SourceHash, DateTimeOffset LoadedAt)
{
    public static TopologyMetaDto Of(TopologyMeta meta) => new(meta.VersionLabel, meta.SourceHash, meta.LoadedAt);
}
