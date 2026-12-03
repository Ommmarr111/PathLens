using System.Net;
using Microsoft.Extensions.Logging;
using PathLens.Infrastructure.Http;

namespace PathLens.Infrastructure.Tempo;

/// <summary>
/// Typed HttpClient for the two Tempo calls the back-end makes (Guidelines §9.3): search and get trace
/// by ID. Base URL and timeout come from <c>Tempo:*</c>. Errors follow the same rules as the
/// Prometheus client (Guidelines §9.2): one retry on connection failure only, never after a timeout.
/// </summary>
public sealed class TempoClient(HttpClient httpClient, ILogger<TempoClient> logger)
{
    private const string Upstream = TempoSpanParser.Upstream;

    /// <summary>
    /// <c>GET /api/search</c> with a TraceQL query on the service name. Tempo takes whole Unix seconds,
    /// so the range is widened to full seconds; callers filter spans by exact time.
    /// </summary>
    public async Task<string> SearchAsync(
        string serviceName, DateTimeOffset start, DateTimeOffset end, int limit, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        if (end < start)
        {
            throw new ArgumentException("The end of the range is before its start.", nameof(end));
        }

        var query = $"{{ resource.service.name = \"{EscapeTraceQlString(serviceName)}\" }}";
        var startSeconds = start.ToUnixTimeSeconds();
        var endSeconds = (end.ToUnixTimeMilliseconds() + 999) / 1000;
        var url = $"api/search?q={Uri.EscapeDataString(query)}&start={startSeconds}&end={endSeconds}&limit={limit}";

        var (_, body) = await SendAsync("search", url, cancellationToken);
        return body;
    }

    /// <summary><c>GET /api/v2/traces/&lt;id&gt;</c>. A 404 is returned as <c>null</c> (unknown trace).</summary>
    public async Task<string?> GetTraceAsync(string traceId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(traceId);

        var (status, body) = await SendAsync("trace", $"api/v2/traces/{Uri.EscapeDataString(traceId)}", cancellationToken, allowNotFound: true);
        return status == HttpStatusCode.NotFound ? null : body;
    }

    /// <summary><c>GET /ready</c> (Guidelines §6.6). Checked on Tempo 2.10.1 in CI.</summary>
    public Task<bool> IsReadyAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        UpstreamHttp.IsReadyAsync(httpClient, Upstream, "ready", timeout, logger, cancellationToken);

    private Task<(HttpStatusCode Status, string Body)> SendAsync(
        string call, string url, CancellationToken cancellationToken, bool allowNotFound = false) =>
        allowNotFound
            ? UpstreamHttp.GetAsync(httpClient, Upstream, call, url, logger, cancellationToken, HttpStatusCode.NotFound)
            : UpstreamHttp.GetAsync(httpClient, Upstream, call, url, logger, cancellationToken);

    private static string EscapeTraceQlString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
