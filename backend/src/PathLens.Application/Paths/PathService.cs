using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Domain.Topology;

namespace PathLens.Application.Paths;

/// <summary>
/// <c>GET /api/paths?from=&amp;to=</c> (Baseline §5). Order of checks: the parameters (400
/// <c>validation_failed</c>), the seed (500 <c>topology_not_loaded</c>), both nodes (404
/// <c>unknown_node</c>), then the path (422 <c>no_path</c>).
/// </summary>
public sealed class PathService(ITopologyRepository repository, IPathFinder pathFinder)
{
    public async Task<Result<NetworkPath>> GetPathAsync(string? from, string? to, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (!NodeId.IsValid(from))
        {
            errors["from"] = ["is required and must be a node ID"];
        }

        if (!NodeId.IsValid(to))
        {
            errors["to"] = ["is required and must be a node ID"];
        }
        else if (string.Equals(from, to, StringComparison.Ordinal))
        {
            errors["to"] = ["must differ from from"];
        }

        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        foreach (var node in new[] { from!, to! })
        {
            if (!await repository.NodeExistsAsync(node, cancellationToken))
            {
                return CommonErrors.UnknownNode(node);
            }
        }

        var hops = await pathFinder.FindPathAsync(from!, to!, cancellationToken);
        if (hops.Count == 0)
        {
            return new Error(ErrorCodes.NoPath, "No path", $"There is no path from '{from}' to '{to}'.");
        }

        return new NetworkPath(from!, to!, hops);
    }
}
