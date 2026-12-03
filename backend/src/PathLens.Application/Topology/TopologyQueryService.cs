using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Domain.Topology;

namespace PathLens.Application.Topology;

/// <summary><c>GET /api/topology</c> (Baseline §5).</summary>
public sealed class TopologyQueryService(ITopologyRepository repository)
{
    public async Task<Result<TopologySnapshot>> GetTopologyAsync(CancellationToken cancellationToken)
    {
        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        return await repository.GetTopologyAsync(cancellationToken);
    }
}
