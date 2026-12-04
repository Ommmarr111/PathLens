using Microsoft.Extensions.Logging;
using PathLens.Application.Abstractions;
using PathLens.Application.Links;
using PathLens.Domain.Traces;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.ServerTime;

/// <summary>
/// C (Baseline §4.2, Guidelines §9.4): <c>server_ms = client_ms − Σ latest a-end probe RTT</c> of the links
/// on the path between the two nodes. A missing or not-fresh probe latency, or no path, gives
/// <c>source_unavailable</c>; an estimate ≤ 0 gives <c>out_of_bounds</c>. Prometheus is a secondary source
/// here: if it fails, every record gets <c>source_unavailable</c> and the request still succeeds (Guidelines §6.5).
/// The latencies are read once per request, for each pair of nodes.
/// </summary>
public sealed class EstimatedServerTimeSource(
    IPathFinder pathFinder,
    LinkMetricsService linkMetrics,
    ILogger<EstimatedServerTimeSource> logger) : IServerTimeSource
{
    public ServerMsSource Source => ServerMsSource.Estimated;

    public async Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(
        IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken)
    {
        var pathRtt = new Dictionary<(string, string), double?>();
        foreach (var pair in requests.Select(r => (r.FromNode, r.ToNode)).Distinct())
        {
            pathRtt[pair] = await PathRoundTripMsAsync(pair.FromNode, pair.ToNode, cancellationToken);
        }

        return requests
            .Select(r => pathRtt[(r.FromNode, r.ToNode)] is double rtt
                ? ServerTimeResult.FromEstimate(r.Span.ClientMs - rtt)
                : ServerTimeResult.SourceUnavailable)
            .ToList();
    }

    /// <summary>Σ latest a-end probe RTT on the path, or null when any of them is missing.</summary>
    private async Task<double?> PathRoundTripMsAsync(string fromNode, string toNode, CancellationToken cancellationToken)
    {
        var hops = await pathFinder.FindPathAsync(fromNode, toNode, cancellationToken);
        if (hops.Count == 0)
        {
            logger.LogWarning("No path from {From} to {To}: server_ms is source_unavailable", fromNode, toNode);
            return null;
        }

        try
        {
            var read = await linkMetrics.ReadAsync(hops.Select(h => h.LinkId).ToList(), cancellationToken);
            if (!read.IsSuccess)
            {
                logger.LogWarning("Link metrics for {From}→{To} failed: {Code}", fromNode, toNode, read.Error.Code);
                return null;
            }

            double sum = 0;
            foreach (var link in read.Value.Snapshot.Links)
            {
                var aEndProbe = link.Probes.First(p => p.SrcIf == link.MeasuredAt);
                if (aEndProbe.LatencyMs is not double latency)
                {
                    logger.LogInformation("No fresh RTT for {Link} ({Status}): server_ms is source_unavailable", link.LinkId, aEndProbe.Status);
                    return null;
                }

                sum += latency;
            }

            return sum;
        }
        catch (Exception e) when (e is UpstreamUnavailableException or UpstreamTimeoutException or UpstreamErrorException)
        {
            logger.LogWarning(e, "Prometheus failed while estimating server_ms: records get source_unavailable");
            return null;
        }
    }
}
