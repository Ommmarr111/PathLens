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
        var url = QueryUrl(promQl, time);
        logger.LogInformation("Prometheus query {Query}", promQl);
        var (_, body) = await UpstreamHttp.GetAsync(httpClient, Upstream, "query", url, logger, cancellationToken);
        var samples = PrometheusResponseParser.ParseVector(body);
        logger.LogInformation("Prometheus query {Query} returned {Count} series", promQl, samples.Count);
        return samples;
    }

    /// <summary>
    /// Runs a range selector (<c>metric[15s]</c>) as an instant query at <paramref name="time"/>: the stored samples, not
    /// computed points. The detector calls it every few seconds, so the query text is logged at Debug only.
    /// </summary>
    public async Task<IReadOnlyList<PrometheusSeries>> QuerySamplesAsync(
        string rangeSelector, DateTimeOffset time, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rangeSelector);
        logger.LogDebug("Prometheus samples {Query}", rangeSelector);
        var (_, body) = await UpstreamHttp.GetAsync(httpClient, Upstream, "query", QueryUrl(rangeSelector, time), logger, cancellationToken);
        return PrometheusResponseParser.ParseMatrix(body);
    }

    private static string QueryUrl(string promQl, DateTimeOffset? time)
    {
        var url = $"api/v1/query?query={Uri.EscapeDataString(promQl)}";
        return time is { } at
            ? url + $"&time={(at.ToUnixTimeMilliseconds() / 1000d).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}"
            : url;
    }

    /// <summary><c>GET /-/ready</c> (Guidelines §6.6).</summary>
    public Task<bool> IsReadyAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        UpstreamHttp.IsReadyAsync(httpClient, Upstream, "-/ready", timeout, logger, cancellationToken);
}
