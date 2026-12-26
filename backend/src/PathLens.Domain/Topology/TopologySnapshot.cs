namespace PathLens.Domain.Topology;

/// <summary>The whole topology graph (OpenAPI <c>Topology</c>). Without <see cref="Monitoring"/> no service is watched.</summary>
public sealed record TopologySnapshot(
    string? VersionLabel, IReadOnlyList<Node> Nodes, IReadOnlyList<Link> Links, Monitoring? Monitoring = null);
