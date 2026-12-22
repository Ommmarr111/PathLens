using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;

namespace PathLens.Application.Reports;

/// <summary>The optional <c>service</c> parameter of every report: the monitored service by default, else one of the topology.</summary>
public sealed class ReportedService(ITopologyRepository topology, IOptions<DetectionOptions> detectionOptions)
{
    public async Task<Result<string>> ResolveAsync(string? service, CancellationToken cancellationToken)
    {
        if (await topology.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var name = service ?? detectionOptions.Value.Service;
        var nodes = (await topology.GetTopologyAsync(cancellationToken)).Nodes;
        return nodes.Any(n => n.Services.Contains(name, StringComparer.Ordinal))
            ? name
            : new Error(ErrorCodes.UnknownNode, "Unknown service", $"Service '{name}' is not in the topology.");
    }
}
