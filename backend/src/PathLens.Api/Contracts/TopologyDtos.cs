using PathLens.Domain.Topology;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>Topology</c>.</summary>
public sealed record TopologyDto(
    string? VersionLabel, MonitoringDto? Monitoring, IReadOnlyList<NodeDto> Nodes, IReadOnlyList<LinkDto> Links)
{
    public static TopologyDto Of(TopologySnapshot topology) => new(
        topology.VersionLabel,
        topology.Monitoring is { } m ? new MonitoringDto(m.Service, m.ServiceNode, m.ClientNode, m.DatabaseNode, m.DnsNode) : null,
        topology.Nodes.Select(n => new NodeDto(
            n.Id,
            n.Type,
            n.Services,
            n.Interfaces.Select(i => new InterfaceDto(i.Id, i.Ifname, i.Ip, i.LinkId)).ToList())).ToList(),
        topology.Links.Select(l => new LinkDto(l.Id, l.AInterfaceId, l.BInterfaceId, l.CapacityMbps, l.Subnet)).ToList());
}

/// <summary>OpenAPI <c>TopologyFile</c>. Validated in Application, so the field may arrive empty.</summary>
public sealed record TopologyFileDto(string? Content);

/// <summary>OpenAPI <c>Monitoring</c>.</summary>
public sealed record MonitoringDto(string Service, string ServiceNode, string ClientNode, string? DatabaseNode, string? DnsNode);

/// <summary>OpenAPI <c>Node</c>.</summary>
public sealed record NodeDto(string Id, NodeType Type, IReadOnlyList<string> Services, IReadOnlyList<InterfaceDto> Interfaces);

/// <summary>OpenAPI <c>Interface</c>.</summary>
public sealed record InterfaceDto(string Id, string Ifname, string Ip, string LinkId);

/// <summary>OpenAPI <c>Link</c>.</summary>
public sealed record LinkDto(string Id, string A, string B, int CapacityMbps, string? Subnet);
