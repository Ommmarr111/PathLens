namespace PathLens.Domain.Topology;

/// <summary>
/// One link between two interfaces (Baseline §6 <c>link</c>; OpenAPI <c>Link</c>).
/// The <c>a</c> end is always a router interface and is where the link is measured (Baseline §3).
/// </summary>
public sealed record Link(string Id, string AInterfaceId, string BInterfaceId, int CapacityMbps, string? Subnet)
{
    public string ANodeId => InterfaceId.NodeIdOf(AInterfaceId);

    public string BNodeId => InterfaceId.NodeIdOf(BInterfaceId);
}
