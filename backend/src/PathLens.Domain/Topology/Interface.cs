namespace PathLens.Domain.Topology;

/// <summary>
/// One node interface (Baseline §6 <c>interface</c>; OpenAPI <c>Interface</c>).
/// <see cref="LinkId"/> is the link this interface is an end of.
/// </summary>
public sealed record Interface(string Id, string NodeId, string Ifname, string Ip, string LinkId);
