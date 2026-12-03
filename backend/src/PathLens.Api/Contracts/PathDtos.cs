using PathLens.Domain.Topology;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>Path</c>.</summary>
public sealed record PathDto(
    string From,
    string To,
    IReadOnlyList<string> Links,
    IReadOnlyList<string> Routers,
    IReadOnlyList<HopDto> Hops)
{
    public static PathDto Of(NetworkPath path) => new(
        path.From,
        path.To,
        path.Links,
        path.Routers,
        path.Hops.Select(h => new HopDto(
            h.HopNo, h.LinkId, h.FromNode, h.EgressInterface, h.IngressInterface, h.ToNode, h.CapacityMbps)).ToList());
}

/// <summary>OpenAPI <c>Hop</c>.</summary>
public sealed record HopDto(
    int HopNo,
    string LinkId,
    string FromNode,
    string EgressInterface,
    string IngressInterface,
    string ToNode,
    int CapacityMbps);
