using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PathLens.Application.Abstractions;
using PathLens.Domain.Evidence;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Evidence;
using PathLens.Infrastructure.Http;

namespace PathLens.Infrastructure.AiService;

/// <summary>
/// Typed HttpClient for <c>POST /v1/analyze</c> of the AI Analysis Service (Phase 2 Baseline §4.6; <c>/ai-service</c>).
/// Base URL and timeout come from <c>AiService:*</c>. Same error rules as the other clients, except that the service's own
/// 503 and 504 (no key, rate limit, model outage or timeout) stay 503 and 504. The reply is stored as it is: a wrong
/// answer of the model arrives with status 200 and <c>valid: false</c>, and is never asked for again.
/// </summary>
public sealed class AiServiceClient(HttpClient httpClient, ILogger<AiServiceClient> logger) : IAiAnalyzer
{
    private const string Upstream = "AI Analysis Service";

    public async Task<AiAnswer> AnalyzeAsync(EvidenceBundle bundle, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        if (httpClient.BaseAddress is null)
        {
            throw new UpstreamUnavailableException(Upstream, "AiService:BaseUrl is not set.");
        }

        var (status, body) = await UpstreamHttp.PostJsonAsync(
            httpClient, Upstream, "analyze", "v1/analyze", EvidenceJson.Serialize(bundle), logger, cancellationToken,
            HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout);
        return status switch
        {
            HttpStatusCode.ServiceUnavailable => throw new UpstreamUnavailableException(Upstream, $"{Upstream} gave no answer: {CodeOf(body)}."),
            HttpStatusCode.GatewayTimeout => throw new UpstreamTimeoutException(Upstream, $"{Upstream} gave no answer: {CodeOf(body)}."),
            _ => Parse(body),
        };
    }

    private static AiAnswer Parse(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var result = root.GetProperty("result");
            var answer = new AiAnswer(
                root.GetProperty("valid").GetBoolean(),
                root.GetProperty("errors").EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList(),
                result.ValueKind switch
                {
                    JsonValueKind.Object => result.GetRawText(),
                    JsonValueKind.Null => null,
                    _ => throw new JsonException("result is not an object."),
                },
                root.GetProperty("raw_output").GetString());

            // What the table analysis can store: a valid answer has a result, any other a result or its raw text.
            return answer.ResultJson is not null || (!answer.Valid && answer.RawOutput is not null)
                ? answer
                : throw new JsonException("The reply holds no answer.");
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new UpstreamErrorException(Upstream, $"{Upstream} sent a reply that is not an analysis.", e);
        }
    }

    /// <summary>The service's error code, for example <c>model_not_configured</c>.</summary>
    private static string CodeOf(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.GetProperty("code").GetString() ?? "unknown";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return "unknown";
        }
    }
}
