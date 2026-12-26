using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace PathLens.Domain.Topology;

/// <summary>
/// The rules of a topology file (Baseline §4.1, D-021, D-091), the same as in <c>/scripts/platform_seed.py</c>. It collects
/// every problem, so one try shows all of them.
/// </summary>
public sealed class TopologyFileCheck
{
    public const string SupportedVersion = "1";
    public const int MaxNodes = 500;
    public const int MaxLinks = 1000;
    public const int MaxNames = 5000;
    public const int MaxLabelLength = 64;

    private readonly List<string> _errors = [];
    private readonly Dictionary<string, FileNode> _nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Interface> _interfaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _ips = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _services = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Link> _links = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _usedBy = new(StringComparer.Ordinal);

    private TopologyFileCheck()
    {
    }

    /// <summary>The network of the file, or its problems. <paramref name="defaultLabel"/> names a file without a label.</summary>
    public static (TopologyDefinition? Definition, IReadOnlyList<string> Errors) Run(TopologyFile file, string defaultLabel)
    {
        ArgumentNullException.ThrowIfNull(file);
        var check = new TopologyFileCheck();
        var definition = check.Read(file, defaultLabel);
        return check._errors.Count == 0 ? (definition, []) : (null, check._errors);
    }

    private TopologyDefinition? Read(TopologyFile file, string defaultLabel)
    {
        if (!CheckSize(file))
        {
            return null;
        }

        if (file.Version is not (null or SupportedVersion))
        {
            _errors.Add($"version must be {SupportedVersion}, not '{file.Version}'");
        }

        var label = string.IsNullOrWhiteSpace(file.Label) ? defaultLabel : file.Label.Trim();
        if (label.Length > MaxLabelLength)
        {
            _errors.Add($"label can have at most {MaxLabelLength} characters");
        }

        foreach (var node in file.Nodes!)
        {
            ReadNode(node);
        }

        foreach (var link in file.Links ?? [])
        {
            ReadLink(link);
        }

        _errors.AddRange(_interfaces.Values.Where(i => !_usedBy.ContainsKey(i.Id))
            .Select(i => $"interface {i.Id} is not an end of any link (it says {Show(i.LinkId)})"));

        var monitoring = file.Monitoring is null ? null : ReadMonitoring(file.Monitoring);
        return new TopologyDefinition(
            new TopologySnapshot(label, Nodes(), Links(), monitoring), _aliases);
    }

    /// <summary>First, so that a huge file is refused before the work starts.</summary>
    private bool CheckSize(TopologyFile file)
    {
        var nodes = file.Nodes?.Count ?? 0;
        var links = file.Links?.Count ?? 0;
        if (nodes == 0)
        {
            _errors.Add("the file has no nodes");
        }

        if (nodes > MaxNodes || links > MaxLinks)
        {
            _errors.Add($"the file has {nodes} nodes and {links} links; at most {MaxNodes} nodes and {MaxLinks} links are supported");
        }
        else if (file.Nodes?.Sum(n => (n?.Interfaces?.Count ?? 0) + (n?.Aliases?.Count ?? 0) + (n?.Services?.Count ?? 0)) > MaxNames)
        {
            _errors.Add($"the file has more than {MaxNames} interfaces, aliases and services");
        }

        return _errors.Count == 0;
    }

    private void ReadNode(FileNode? node)
    {
        if (node?.Id is not { Length: > 0 } id)
        {
            _errors.Add("a node has no id");
            return;
        }

        if (!NodeId.IsValid(id))
        {
            _errors.Add($"node '{id}': the id can have up to 64 letters, digits, dots, dashes and underscores");
        }

        if (!_nodes.TryAdd(id, node))
        {
            _errors.Add($"duplicate node id {id}");
            return;
        }

        if (node.Type is not ("router" or "host"))
        {
            _errors.Add($"node {id}: type must be router or host, not {Show(node.Type)}");
        }

        foreach (var service in node.Services ?? [])
        {
            if (string.IsNullOrWhiteSpace(service))
            {
                _errors.Add($"node {id}: a service has no name");
            }
            else if (!_services.TryAdd(service, id))
            {
                _errors.Add($"duplicate service {service} ({_services[service]} and {id})");
            }
        }

        var ips = (node.Interfaces ?? []).Select(i => ReadInterface(id, i)).OfType<string>().ToList();

        // A node always answers to its own id and IPs; `aliases` adds its other names, like the container name.
        foreach (var alias in (node.Aliases ?? []).Append(id).Concat(ips).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (!_aliases.TryAdd(alias, id))
            {
                _errors.Add($"duplicate alias {alias} ({_aliases[alias]} and {id})");
            }
        }
    }

    /// <summary>Returns the interface's IP when it is one.</summary>
    private string? ReadInterface(string nodeId, FileInterface? item)
    {
        var id = item?.Id;
        if (!InterfaceId.IsValid(id) || InterfaceId.NodeIdOf(id!) != nodeId)
        {
            _errors.Add($"interface {Show(id)} on node {nodeId}: the id must be {nodeId}:<port>, and a port name can have letters, digits, dots, dashes and underscores");
            return null;
        }

        var ip = item!.Ip;
        if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != AddressFamily.InterNetwork || address.ToString() != ip)
        {
            _errors.Add($"interface {id}: ip {Show(ip)} is not an IPv4 address");
            ip = null;
        }
        else if (!_ips.TryAdd(ip, id!))
        {
            _errors.Add($"duplicate IP {ip} ({_ips[ip]} and {id})");
            ip = null;
        }

        if (!_interfaces.TryAdd(id!, new Interface(id!, nodeId, id![(nodeId.Length + 1)..], ip ?? string.Empty, item.Link ?? string.Empty)))
        {
            _errors.Add($"duplicate interface id {id}");
        }

        return ip;
    }

    private void ReadLink(FileLink? link)
    {
        if (link?.Id is not { Length: > 0 } id)
        {
            _errors.Add("a link has no id");
            return;
        }

        if (!LinkId.IsValid(id))
        {
            _errors.Add($"link '{id}': the id must be L and a number, like L12");
        }

        if (!int.TryParse(link.CapacityMbps, NumberStyles.None, CultureInfo.InvariantCulture, out var capacity) || capacity <= 0)
        {
            _errors.Add($"link {id}: capacity_mbps must be a whole number above 0, not {Show(link.CapacityMbps)}");
        }

        IPNetwork? subnet = null;
        if (link.Subnet is not null)
        {
            // TryParse also takes 10.0.2.7/24, an address in a network, and cuts it.
            if (IPNetwork.TryParse(link.Subnet, out var parsed) && parsed.ToString() == link.Subnet
                && parsed.BaseAddress.AddressFamily == AddressFamily.InterNetwork)
            {
                subnet = parsed;
            }
            else
            {
                _errors.Add($"link {id}: subnet {Show(link.Subnet)} is not a network, like 10.0.2.0/24");
            }
        }

        if (!_links.TryAdd(id, new Link(id, link.A ?? string.Empty, link.B ?? string.Empty, capacity, subnet?.ToString())))
        {
            _errors.Add($"duplicate link id {id}");
            return;
        }

        if (link.A is not null && link.A == link.B)
        {
            _errors.Add($"link {id}: a and b are the same interface");
            return;
        }

        ReadEnd(id, "a", link.A, subnet);
        ReadEnd(id, "b", link.B, subnet);
        if (link.A is not null && _interfaces.TryGetValue(link.A, out var a) && _nodes[a.NodeId].Type != "router")
        {
            _errors.Add($"link {id}: the a end must be a router interface, because links are measured there");
        }
    }

    private void ReadEnd(string linkId, string end, string? interfaceId, IPNetwork? subnet)
    {
        if (interfaceId is null || !_interfaces.TryGetValue(interfaceId, out var item))
        {
            _errors.Add($"link {linkId}: {end} end {Show(interfaceId)} is not an interface");
            return;
        }

        if (!_usedBy.TryAdd(interfaceId, linkId))
        {
            _errors.Add($"interface {interfaceId} is used by two links ({_usedBy[interfaceId]} and {linkId})");
        }

        if (item.LinkId != linkId)
        {
            _errors.Add($"interface {interfaceId} says link {Show(item.LinkId)}, but link {linkId} uses it");
        }

        if (subnet is { } network && item.Ip.Length > 0 && !network.Contains(IPAddress.Parse(item.Ip)))
        {
            _errors.Add($"interface {interfaceId}: IP {item.Ip} is outside {linkId} subnet {network}");
        }
    }

    private Monitoring? ReadMonitoring(FileMonitoring section)
    {
        var before = _errors.Count;
        var serviceNode = section.Service is null ? null : _services.GetValueOrDefault(section.Service);
        if (serviceNode is null)
        {
            _errors.Add($"monitoring: service {Show(section.Service)} is not under services of any node");
        }

        foreach (var (key, nodeId) in new[] { ("client", section.Client), ("database", section.Database), ("dns", section.Dns) })
        {
            if (nodeId is null ? key == "client" : !_nodes.ContainsKey(nodeId))
            {
                _errors.Add($"monitoring: {key} {Show(nodeId)} is not a node");
            }
        }

        var used = new[] { serviceNode, section.Client, section.Database, section.Dns }.OfType<string>().ToList();
        if (used.Distinct(StringComparer.Ordinal).Count() != used.Count)
        {
            _errors.Add("monitoring: the service, client, database and dns must be on different nodes");
        }

        // The ways can only be checked on a graph without other problems.
        if (_errors.Count > 0)
        {
            return null;
        }

        var ways = new[] { (section.Client!, serviceNode!), (serviceNode!, section.Database), (serviceNode!, section.Dns) };
        _errors.AddRange(ways.Where(w => w.Item2 is not null && !Connected(w.Item1, w.Item2))
            .Select(w => $"monitoring: there is no path from {w.Item1} to {w.Item2} (only routers pass traffic on)"));
        return _errors.Count > before ? null : new Monitoring(section.Service!, serviceNode!, section.Client!, section.Database, section.Dns);
    }

    /// <summary>The rule of <c>topology_path</c>: only routers are transit nodes.</summary>
    private bool Connected(string from, string to)
    {
        var neighbours = _links.Values
            .SelectMany(l => new[] { (From: l.ANodeId, To: l.BNodeId), (From: l.BNodeId, To: l.ANodeId) })
            .ToLookup(e => e.From, e => e.To, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal) { from };
        var next = new Queue<string>([from]);
        while (next.TryDequeue(out var here))
        {
            if (here == to)
            {
                return true;
            }

            foreach (var node in here == from || _nodes[here].Type == "router" ? neighbours[here] : [])
            {
                if (seen.Add(node))
                {
                    next.Enqueue(node);
                }
            }
        }

        return false;
    }

    /// <summary>The order of <c>GET /api/topology</c>: routers first, then hosts.</summary>
    private List<Node> Nodes()
    {
        var interfaces = _interfaces.Values.ToLookup(i => i.NodeId, StringComparer.Ordinal);
        return _nodes
            .Select(n => new Node(
                n.Key,
                n.Value.Type == "router" ? NodeType.Router : NodeType.Host,
                (n.Value.Services ?? []).OfType<string>().Order(StringComparer.Ordinal).ToList(),
                interfaces[n.Key].OrderBy(i => i.Id, StringComparer.Ordinal).ToList()))
            .OrderBy(n => n.Type)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .ToList();
    }

    private List<Link> Links() =>
        _links.Values.OrderBy(l => l.Id.Length).ThenBy(l => l.Id, StringComparer.Ordinal).ToList();

    private static string Show(string? value) => string.IsNullOrEmpty(value) ? "(missing)" : $"'{value}'";
}
