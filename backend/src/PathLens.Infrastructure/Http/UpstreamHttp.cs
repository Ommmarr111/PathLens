using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.Logging;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.Http;

/// <summary>
/// The error rules shared by the Prometheus and Tempo clients (Guidelines §9.2, §9.3):
/// one retry on connection failure only, never after a timeout; unreachable → 503
/// <c>upstream_unavailable</c>, timeout → 504 <c>upstream_timeout</c>, error reply → 502 <c>upstream_error</c>.
/// </summary>
internal static class UpstreamHttp
{
    public static async Task<(HttpStatusCode Status, string Body)> GetAsync(
        HttpClient httpClient,
        string upstream,
        string call,
        string url,
        ILogger logger,
        CancellationToken cancellationToken,
        params HttpStatusCode[] acceptedErrorStatuses)
    {
        for (var attempt = 1; ; attempt++)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                using var response = await httpClient.GetAsync(url, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                logger.LogInformation(
                    "{Upstream} {Call} answered {Status} in {ElapsedMs} ms",
                    upstream,
                    call,
                    (int)response.StatusCode,
                    stopwatch.ElapsedMilliseconds);

                if (response.IsSuccessStatusCode || acceptedErrorStatuses.Contains(response.StatusCode))
                {
                    return (response.StatusCode, body);
                }

                logger.LogError(
                    "{Upstream} {Call} failed with {Status}: {Url} {Body}",
                    upstream,
                    call,
                    (int)response.StatusCode,
                    url,
                    body.Length <= 500 ? body : body[..500]);
                throw new UpstreamErrorException(upstream, $"{upstream} {call} returned {(int)response.StatusCode}.");
            }
            catch (HttpRequestException e) when (IsConnectionFailure(e) && attempt == 1)
            {
                logger.LogWarning(e, "{Upstream} {Call} could not connect; retrying once", upstream, call);
            }
            catch (HttpRequestException e)
            {
                logger.LogError(e, "{Upstream} {Call} unreachable", upstream, call);
                throw new UpstreamUnavailableException(upstream, $"{upstream} could not be reached.", e);
            }
            catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
            {
                // HttpClient.Timeout ran out; the caller did not cancel. Never retried.
                logger.LogError(e, "{Upstream} {Call} timed out after {ElapsedMs} ms", upstream, call, stopwatch.ElapsedMilliseconds);
                throw new UpstreamTimeoutException(upstream, $"{upstream} did not answer in time.", e);
            }
        }
    }

    /// <summary>
    /// Readiness for <c>/api/health</c> (Guidelines §6.6): true only for a 2xx answer within
    /// <paramref name="timeout"/>. Never throws, except when the caller cancels.
    /// </summary>
    public static async Task<bool> IsReadyAsync(
        HttpClient httpClient, string upstream, string url, TimeSpan timeout, ILogger logger, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(timeout);
        try
        {
            using var response = await httpClient.GetAsync(url, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("{Upstream} readiness answered {Status}", upstream, (int)response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(e, "{Upstream} readiness check failed", upstream);
            return false;
        }
    }

    private static bool IsConnectionFailure(HttpRequestException e) =>
        e.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError;
}
