using PathLens.Application.Abstractions;
using PathLens.Application.Common;

namespace PathLens.Application.Reports;

/// <summary>The optional <c>service</c> parameter of every report: the watched service by default, else one of the topology.</summary>
public sealed class ReportedService(ITopologyRepository repository)
{
    public async Task<Result<string>> ResolveAsync(string? service, CancellationToken cancellationToken)
    {
        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var topology = await repository.GetTopologyAsync(cancellationToken);
        if ((service ?? topology.Monitoring?.Service) is not { } name)
        {
            return new Error(ErrorCodes.UnknownNode, "Unknown service", "The topology names no service to watch (monitoring).");
        }

        return topology.Nodes.Any(n => n.Services.Contains(name, StringComparer.Ordinal))
            ? name
            : new Error(ErrorCodes.UnknownNode, "Unknown service", $"Service '{name}' is not in the topology.");
    }
}
