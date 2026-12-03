namespace PathLens.Domain.Topology;

/// <summary>The latest seed of the platform database (Baseline §6 <c>topology_meta</c>; OpenAPI <c>TopologyMeta</c>).</summary>
public sealed record TopologyMeta(string? VersionLabel, string SourceHash, DateTimeOffset LoadedAt);
