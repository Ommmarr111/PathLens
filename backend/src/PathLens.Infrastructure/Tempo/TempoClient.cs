using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using PathLens.Infrastructure.Errors;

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

    private async Task<(HttpStatusCode Status, string Body)> SendAsync(
        string call, string url, CancellationToken cancellationToken, bool allowNotFound = false)
    {
        for (var attempt = 1; ; attempt++)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                using var response = await httpClient.GetAsync(url, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                logger.LogInformation(
                    "Tempo {Call} answered {Status} in {ElapsedMs} ms",
                    call,
                    (int)response.StatusCode,
                    stopwatch.ElapsedMilliseconds);

                if (response.IsSuccessStatusCode || (allowNotFound && response.StatusCode == HttpStatusCode.NotFound))
                {
                    return (response.StatusCode, body);
                }

                logger.LogError("Tempo {Call} failed with {Status}: {Url} {Body}", call, (int)response.StatusCode, url, Truncate(body));
                throw new UpstreamErrorException(Upstream, $"Tempo {call} returned {(int)response.StatusCode}.");
            }
            catch (HttpRequestException e) when (IsConnectionFailure(e) && attempt == 1)
            {
                logger.LogWarning(e, "Tempo {Call} could not connect; retrying once", call);
            }
            catch (HttpRequestException e)
            {
                logger.LogError(e, "Tempo {Call} unreachable", call);
                throw new UpstreamUnavailableException(Upstream, "Tempo could not be reached.", e);
            }
            catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
            {
                // HttpClient.Timeout ran out; the caller did not cancel. Never retried.
                logger.LogError(e, "Tempo {Call} timed out after {ElapsedMs} ms", call, stopwatch.ElapsedMilliseconds);
                throw new UpstreamTimeoutException(Upstream, "Tempo did not answer in time.", e);
            }
        }
    }

    private static bool IsConnectionFailure(HttpRequestException e) =>
        e.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError;

    private static string EscapeTraceQlString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);

    private static string Truncate(string body) => body.Length <= 500 ? body : body[..500];
}
