namespace PathLens.Domain.Topology;

/// <summary>A service name and the node it runs on (Baseline §6 <c>service</c>).</summary>
public sealed record Service(string Name, string NodeId);
