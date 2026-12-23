using PathLens.Domain.Topology;

namespace PathLens.Application.Abstractions;

/// <summary>
/// Reads the platform database (Baseline §4.1, §6). The database being down is an exception
/// (503 <c>platform_db_unavailable</c>, edge case 2).
/// </summary>
public interface ITopologyRepository
{
    /// <summary>The latest seed, or <c>null</c> if the topology is not seeded (edge case 1).</summary>
    Task<TopologyMeta?> GetMetaAsync(CancellationToken cancellationToken);

    Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken);

    Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken);

    /// <summary>
    /// Outside names (container names, IPs, peer addresses) → node IDs, through the alias table only.
    /// Exact and case-sensitive. Names that are not aliases are left out of the result.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(
        IReadOnlyCollection<string> aliases, CancellationToken cancellationToken);

    /// <summary>Node IDs → their aliases (for example container names), sorted. Unknown nodes are left out.</summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
        IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken);
}
