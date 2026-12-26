using PathLens.Application.Abstractions;
using PathLens.Domain.Topology;

namespace PathLens.UnitTests.Application.Paths;

/// <summary>Hand-written fakes for the platform database (Guidelines §5, §12).</summary>
internal sealed class FakeTopology(bool seeded = true, params string[] nodes) : ITopologyRepository, IPathFinder
{
    public List<PathHop> Hops { get; } = [];

    public Task<TopologyMeta?> GetMetaAsync(CancellationToken cancellationToken) =>
        Task.FromResult(seeded ? new TopologyMeta("v6", "sha256:00", DateTimeOffset.UnixEpoch) : null);

    public Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new TopologySnapshot("v6", [], []));

    public Task<Monitoring?> GetMonitoringAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken) =>
        Task.FromResult(nodes.Contains(nodeId));

    public Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(
        IReadOnlyCollection<string> aliases, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

    public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
        IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<IReadOnlyList<PathHop>> FindPathAsync(string fromNode, string toNode, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PathHop>>(Hops);
}
