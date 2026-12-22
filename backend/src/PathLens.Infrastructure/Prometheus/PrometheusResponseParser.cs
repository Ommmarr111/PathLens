using System.Globalization;
using System.Text.Json;
using PathLens.Infrastructure.Errors;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// Reads Prometheus HTTP API replies (<c>/api/v1/query</c>, general knowledge of the API, checked
/// against a real Prometheus in CI; D-022): instant vectors, and matrices from range selectors (the detector, BE-12).
/// A reply with <c>"status": "error"</c> or another shape is an upstream error (502).
/// </summary>
public static class PrometheusResponseParser
{
    public const string Upstream = "Prometheus";

    public static IReadOnlyList<PrometheusSample> ParseVector(string json) => Parse(json, "vector", series =>
    {
        // "value": [ <unix seconds, fractional>, "<value as text>" ]
        var (time, value) = Point(series.GetProperty("value"));
        return new PrometheusSample(Labels(series), time, value);
    });

    /// <summary>The reply to a range selector (<c>metric[15s]</c>): every series with its stored samples.</summary>
    public static IReadOnlyList<PrometheusSeries> ParseMatrix(string json) => Parse(json, "matrix", series =>
        new PrometheusSeries(Labels(series), series.GetProperty("values").EnumerateArray().Select(Point).ToList()));

    private static List<T> Parse<T>(string json, string expectedType, Func<JsonElement, T> read)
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
            if (resultType != expectedType)
            {
                throw new UpstreamErrorException(Upstream, $"Expected an instant query result of type {expectedType}, got '{resultType}'.");
            }

            return data.GetProperty("result").EnumerateArray().Select(read).ToList();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            throw new UpstreamErrorException(Upstream, "Prometheus returned a reply that could not be read.", e);
        }
    }

    private static Dictionary<string, string> Labels(JsonElement series) =>
        series.GetProperty("metric").EnumerateObject().ToDictionary(l => l.Name, l => l.Value.GetString()!, StringComparer.Ordinal);

    private static (DateTimeOffset Time, double Value) Point(JsonElement pair) => (
        DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(pair[0].GetDouble() * 1000)),
        ParseValue(pair[1].GetString()!));

    /// <summary>Prometheus writes values as text, including <c>NaN</c>, <c>+Inf</c> and <c>-Inf</c>.</summary>
    public static double ParseValue(string text) => text switch
    {
        "NaN" => double.NaN,
        "+Inf" => double.PositiveInfinity,
        "-Inf" => double.NegativeInfinity,
        _ => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture),
    };
}
