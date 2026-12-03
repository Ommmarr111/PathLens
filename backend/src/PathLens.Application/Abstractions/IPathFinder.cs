using PathLens.Domain.Topology;

namespace PathLens.Application.Abstractions;

/// <summary>The directional path between two nodes (<c>topology_path</c>, Baseline §4.1).</summary>
public interface IPathFinder
{
    /// <summary>The ordered hops, or an empty list when there is no path.</summary>
    Task<IReadOnlyList<PathHop>> FindPathAsync(string fromNode, string toNode, CancellationToken cancellationToken);
}
