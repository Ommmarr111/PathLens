namespace PathLens.Application.Options;

/// <summary><c>Topology:*</c> (D-091).</summary>
public sealed class TopologyFileOptions
{
    public const string SectionName = "Topology";

    /// <summary>A topology file on the server, loaded at start-up when it changed. Empty: the stored topology stays as it is.</summary>
    public string? File { get; set; }
}
