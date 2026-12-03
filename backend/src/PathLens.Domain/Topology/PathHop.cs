namespace PathLens.Domain.Topology;

/// <summary>One hop of a directional path, as returned by <c>topology_path</c> (Baseline §4.1; OpenAPI <c>Hop</c>).</summary>
public sealed record PathHop(
    int HopNo,
    string LinkId,
    string FromNode,
    string EgressInterface,
    string IngressInterface,
    string ToNode,
    int CapacityMbps);
