using Microsoft.Extensions.Logging;
using PathLens.Infrastructure.Http;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// Typed HttpClient for Prometheus (Guidelines §9.2): instant queries on <c>/api/v1/query</c> and the
/// readiness check <c>/-/ready</c> (both checked against a real Prometheus in CI). Base URL and the
/// 5 s timeout come from <c>Prometheus:*</c>. Every query is logged with its duration (§9.2 "Log").
/// </summary>
public sealed class PrometheusClient(HttpClient httpClient, ILogger<PrometheusClient> logger)
{
    private const string Upstream = PrometheusResponseParser.Upstream;

    /// <summary>Runs an instant query, at <paramref name="time"/> or now.</summary>
    public async Task<IReadOnlyList<PrometheusSample>> QueryAsync(
        string promQl, DateTimeOffset? time, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(promQl);
        var url = $"api/v1/query?query={Uri.EscapeDataString(promQl)}";
        if (time is { } at)
        {
            url += $"&time={(at.ToUnixTimeMilliseconds() / 1000d).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}";
        }

        logger.LogInformation("Prometheus query {Query}", promQl);
        var (_, body) = await UpstreamHttp.GetAsync(httpClient, Upstream, "query", url, logger, cancellationToken);
        var samples = PrometheusResponseParser.ParseVector(body);
        logger.LogInformation("Prometheus query {Query} returned {Count} series", promQl, samples.Count);
        return samples;
    }

    /// <summary><c>GET /-/ready</c> (Guidelines §6.6).</summary>
    public Task<bool> IsReadyAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        UpstreamHttp.IsReadyAsync(httpClient, Upstream, "-/ready", timeout, logger, cancellationToken);
}
