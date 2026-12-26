namespace PathLens.Domain.Topology;

/// <summary>A topology file that passed every check: the graph, and the names that stand for its nodes (alias → node ID).</summary>
public sealed record TopologyDefinition(TopologySnapshot Snapshot, IReadOnlyDictionary<string, string> Aliases);
