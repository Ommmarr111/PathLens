using PathLens.Domain.Topology;

namespace PathLens.Application.Abstractions;

/// <summary>Writes the topology tables of the platform database (D-091). Everything else only reads them (<see cref="ITopologyRepository"/>).</summary>
public interface ITopologyStore
{
    /// <summary>
    /// Replaces the stored topology in one transaction: readers see the old network or the new one, never a mix.
    /// Open incidents of a service that the new network does not watch are resolved, because nobody would do it later.
    /// </summary>
    /// <returns>The number of incidents that were resolved.</returns>
    Task<int> ReplaceAsync(TopologyDefinition definition, string sourceHash, TopologySource source, CancellationToken cancellationToken);

    /// <summary>The hash of the topology file that was loaded last at start-up (or as the seed); null when none was.</summary>
    Task<string?> FindLastFileHashAsync(CancellationToken cancellationToken);
}

/// <summary>Where a stored topology came from (<c>topology_meta.source</c>).</summary>
public enum TopologySource
{
    /// <summary>The file on the server: the seed, or <c>Topology:File</c> at start-up.</summary>
    File,

    /// <summary>An admin sent it (<c>POST /api/topology</c>).</summary>
    Upload,
}
