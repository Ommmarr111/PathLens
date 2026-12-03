namespace PathLens.Domain.Topology;

/// <summary>The whole topology graph (OpenAPI <c>Topology</c>).</summary>
public sealed record TopologySnapshot(string? VersionLabel, IReadOnlyList<Node> Nodes, IReadOnlyList<Link> Links);
