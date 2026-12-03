using System.Globalization;
using System.Text.Json;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// Reads Prometheus HTTP API replies (<c>/api/v1/query</c>, general knowledge of the API, checked
/// against a real Prometheus in CI; D-022). Only instant vectors are used in Phase 1.
/// A reply with <c>"status": "error"</c> or another shape is an upstream error (502).
/// </summary>
public static class PrometheusResponseParser
{
    public const string Upstream = "Prometheus";

    public static IReadOnlyList<PrometheusSample> ParseVector(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("status").GetString() != "success")
            {
                var error = root.TryGetProperty("error", out var e) ? e.GetString() : "no error text";
                throw new UpstreamErrorException(Upstream, $"Prometheus returned an error: {error}");
            }

            var data = root.GetProperty("data");
            var resultType = data.GetProperty("resultType").GetString();
            if (resultType != "vector")
            {
                throw new UpstreamErrorException(Upstream, $"Expected an instant vector, got '{resultType}'.");
            }

            var samples = new List<PrometheusSample>();
            foreach (var series in data.GetProperty("result").EnumerateArray())
            {
                var labels = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var label in series.GetProperty("metric").EnumerateObject())
                {
                    labels[label.Name] = label.Value.GetString()!;
                }

                // "value": [ <unix seconds, fractional>, "<value as text>" ]
                var value = series.GetProperty("value");
                var seconds = value[0].GetDouble();
                samples.Add(new PrometheusSample(
                    labels,
                    DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(seconds * 1000)),
                    ParseValue(value[1].GetString()!)));
            }

            return samples;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            throw new UpstreamErrorException(Upstream, "Prometheus returned a reply that could not be read.", e);
        }
    }

    /// <summary>Prometheus writes values as text, including <c>NaN</c>, <c>+Inf</c> and <c>-Inf</c>.</summary>
    public static double ParseValue(string text) => text switch
    {
        "NaN" => double.NaN,
        "+Inf" => double.PositiveInfinity,
        "-Inf" => double.NegativeInfinity,
        _ => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture),
    };
}
