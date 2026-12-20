using System.Globalization;
using System.Text.Json;
using PathLens.Application.Abstractions;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.Tempo;

/// <summary>
/// Turns Tempo replies into <see cref="SpanModel"/> (Guidelines §9.3). The reply format was checked
/// on Tempo 2.10.1 (fixtures in <c>tests/fixtures/tempo</c>, D-019):
/// <list type="bullet">
/// <item><c>/api/v2/traces/&lt;id&gt;</c> returns <c>{"trace":{"resourceSpans":[…]}}</c>; an unknown trace
/// returns 200 with an empty <c>trace</c>.</item>
/// <item>Span IDs in traces are base64; trace IDs in search results are hex without leading zeros.</item>
/// </list>
/// A reply that does not have this shape is an upstream error (502).
/// </summary>
public static class TempoSpanParser
{
    public const string Upstream = "Tempo";

    /// <summary>Trace IDs from a search reply, as 32-digit lowercase hex.</summary>
    public static IReadOnlyList<string> ParseSearch(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("traces", out var traces))
            {
                return [];
            }

            var ids = new List<string>();
            foreach (var trace in traces.EnumerateArray())
            {
                ids.Add(NormaliseHexTraceId(trace.GetProperty("traceID").GetString()));
            }

            return ids;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new UpstreamErrorException(Upstream, "Tempo returned a search reply that could not be read.", e);
        }
    }

    /// <summary>The spans of a <c>/api/v2/traces/&lt;id&gt;</c> reply; empty for an unknown trace.</summary>
    public static IReadOnlyList<SpanModel> ParseTrace(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var spans = new List<SpanModel>();
            if (!document.RootElement.TryGetProperty("trace", out var trace)
                || !trace.TryGetProperty("resourceSpans", out var resourceSpans))
            {
                return spans;
            }

            foreach (var resourceSpan in resourceSpans.EnumerateArray())
            {
                var serviceName = resourceSpan.TryGetProperty("resource", out var resource)
                    ? ReadAttributes(resource).GetValueOrDefault("service.name")
                    : null;

                if (!resourceSpan.TryGetProperty("scopeSpans", out var scopeSpans))
                {
                    continue;
                }

                foreach (var scopeSpan in scopeSpans.EnumerateArray())
                {
                    if (!scopeSpan.TryGetProperty("spans", out var spanArray))
                    {
                        continue;
                    }

                    foreach (var span in spanArray.EnumerateArray())
                    {
                        spans.Add(ReadSpan(span, serviceName));
                    }
                }
            }

            return spans;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new UpstreamErrorException(Upstream, "Tempo returned a trace that could not be read.", e);
        }
    }

    private static SpanModel ReadSpan(JsonElement span, string? serviceName)
    {
        var parent = span.TryGetProperty("parentSpanId", out var parentElement) ? parentElement.GetString() : null;

        return new SpanModel(
            TraceId: IdToHex(span.GetProperty("traceId").GetString(), 16),
            SpanId: IdToHex(span.GetProperty("spanId").GetString(), 8),
            ParentSpanId: string.IsNullOrEmpty(parent) ? null : IdToHex(parent, 8),
            Kind: ReadKind(span),
            StartNs: ReadInt64(span.GetProperty("startTimeUnixNano")),
            EndNs: ReadInt64(span.GetProperty("endTimeUnixNano")),
            ServiceName: serviceName,
            Attributes: ReadAttributes(span),
            IsError: ReadIsError(span));
    }

    /// <summary>OTLP JSON span status: <c>{"code": 2}</c> or <c>{"code": "STATUS_CODE_ERROR"}</c> is ERROR; a missing code is UNSET.</summary>
    private static bool ReadIsError(JsonElement span)
    {
        if (!span.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.Object
            || !status.TryGetProperty("code", out var code))
        {
            return false;
        }

        return code.ValueKind == JsonValueKind.Number
            ? code.GetInt32() == 2
            : code.GetString() == "STATUS_CODE_ERROR";
    }

    private static Dictionary<string, string> ReadAttributes(JsonElement owner)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!owner.TryGetProperty("attributes", out var attributes))
        {
            return result;
        }

        foreach (var attribute in attributes.EnumerateArray())
        {
            var key = attribute.GetProperty("key").GetString()!;
            var value = attribute.GetProperty("value");
            if (value.TryGetProperty("stringValue", out var text))
            {
                result[key] = text.GetString()!;
            }
            else if (value.TryGetProperty("intValue", out var number))
            {
                // OTLP JSON writes 64-bit integers as strings.
                result[key] = number.ValueKind == JsonValueKind.String
                    ? number.GetString()!
                    : number.GetInt64().ToString(CultureInfo.InvariantCulture);
            }
            else if (value.TryGetProperty("boolValue", out var flag))
            {
                result[key] = flag.GetBoolean() ? "true" : "false";
            }
            else if (value.TryGetProperty("doubleValue", out var real))
            {
                result[key] = real.GetDouble().ToString("R", CultureInfo.InvariantCulture);
            }
            else
            {
                // Arrays and nested values are not used by the back-end; keep their JSON text.
                result[key] = value.GetRawText();
            }
        }

        return result;
    }

    private static SpanKind ReadKind(JsonElement span)
    {
        if (!span.TryGetProperty("kind", out var kind))
        {
            return SpanKind.Unspecified;
        }

        if (kind.ValueKind == JsonValueKind.Number)
        {
            var value = kind.GetInt32();
            return value is >= 0 and <= 5 ? (SpanKind)value : SpanKind.Unspecified;
        }

        return kind.GetString() switch
        {
            "SPAN_KIND_INTERNAL" => SpanKind.Internal,
            "SPAN_KIND_SERVER" => SpanKind.Server,
            "SPAN_KIND_CLIENT" => SpanKind.Client,
            "SPAN_KIND_PRODUCER" => SpanKind.Producer,
            "SPAN_KIND_CONSUMER" => SpanKind.Consumer,
            _ => SpanKind.Unspecified,
        };
    }

    private static long ReadInt64(JsonElement element) => element.ValueKind == JsonValueKind.String
        ? long.Parse(element.GetString()!, NumberStyles.None, CultureInfo.InvariantCulture)
        : element.GetInt64();

    /// <summary>A span or trace ID as lowercase hex. Accepts hex of the full length or base64.</summary>
    private static string IdToHex(string? value, int byteLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new FormatException("An ID is missing.");
        }

        if (value.Length == byteLength * 2 && IsHex(value))
        {
            return value.ToLowerInvariant();
        }

        var bytes = Convert.FromBase64String(value);
        if (bytes.Length != byteLength)
        {
            throw new FormatException($"An ID has {bytes.Length} bytes, expected {byteLength}.");
        }

        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>Search results drop leading zeros of the trace ID: pad back to 32 digits.</summary>
    private static string NormaliseHexTraceId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 32 || !IsHex(value))
        {
            throw new FormatException($"'{value}' is not a trace ID.");
        }

        return value.ToLowerInvariant().PadLeft(32, '0');
    }

    private static bool IsHex(string value) => value.All(char.IsAsciiHexDigit);
}
