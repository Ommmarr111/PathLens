namespace PathLens.Domain.Topology;

/// <summary>One node with its services and interfaces (Baseline §6; OpenAPI <c>Node</c>).</summary>
public sealed record Node(
    string Id,
    NodeType Type,
    IReadOnlyList<string> Services,
    IReadOnlyList<Interface> Interfaces);
