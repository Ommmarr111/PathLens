namespace PathLens.Domain.Topology;

/// <summary>
/// What a topology file says, before any check (<c>/lab/topology.yaml</c> is the example): every value may be missing or
/// wrong, so everything is text. <see cref="TopologyFileCheck"/> turns it into a <see cref="TopologyDefinition"/>.
/// </summary>
public sealed class TopologyFile
{
    public string? Version { get; init; }

    public string? Label { get; init; }

    public FileMonitoring? Monitoring { get; init; }

    public List<FileNode?>? Nodes { get; init; }

    public List<FileLink?>? Links { get; init; }
}

public sealed class FileMonitoring
{
    public string? Service { get; init; }

    public string? Client { get; init; }

    public string? Database { get; init; }

    public string? Dns { get; init; }
}

public sealed class FileNode
{
    public string? Id { get; init; }

    public string? Type { get; init; }

    public List<string?>? Services { get; init; }

    public List<string?>? Aliases { get; init; }

    public List<FileInterface?>? Interfaces { get; init; }
}

public sealed class FileInterface
{
    public string? Id { get; init; }

    public string? Ip { get; init; }

    public string? Link { get; init; }
}

public sealed class FileLink
{
    public string? Id { get; init; }

    public string? A { get; init; }

    public string? B { get; init; }

    public string? CapacityMbps { get; init; }

    public string? Subnet { get; init; }
}
