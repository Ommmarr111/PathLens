namespace PathLens.Domain.Topology;

/// <summary>
/// What PathLens watches in a network (OpenAPI <c>Monitoring</c>; the <c>monitoring</c> section of a topology file, D-091):
/// the service, the node it runs on, the node its users sit on, and the nodes it calls. A service may have no database
/// and a network no resolver.
/// </summary>
public sealed record Monitoring(string Service, string ServiceNode, string ClientNode, string? DatabaseNode, string? DnsNode);
