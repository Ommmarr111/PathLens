using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Traces;

namespace PathLens.Infrastructure.Evidence;

/// <summary>
/// The JSON text of bundles and analysis results (Guidelines Phase 2 Addendum §3: bundle JSON is parsed and written in
/// Infrastructure). Same format as the API: snake_case names and enum values, nulls written, times in UTC ending in <c>Z</c>.
/// </summary>
public static class EvidenceJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false),
            new UtcConverter(),
            new TraceRecordConverter(),
        },
    };

    public static string Serialize(EvidenceBundle bundle) => JsonSerializer.Serialize(bundle, Options);

    public static string Serialize(AnalysisResult result) => JsonSerializer.Serialize(result, Options);

    /// <summary>Reads a bundle (for example a stored <c>evidence_bundle.body</c>). Text that is not a bundle throws <see cref="JsonException"/>.</summary>
    public static EvidenceBundle DeserializeBundle(string json) =>
        JsonSerializer.Deserialize<EvidenceBundle>(json, Options) ?? throw new JsonException("The bundle is null.");

    /// <summary>The rank 1 suspect of a stored result, or <c>null</c> when it has none (<c>insufficient_evidence</c>).</summary>
    public static Suspect? TopSuspectOf(string resultJson)
    {
        using var document = JsonDocument.Parse(resultJson);
        return document.RootElement.GetProperty("suspects").Deserialize<List<Suspect>>(Options)?.FirstOrDefault(s => s.Rank == 1);
    }

    private sealed class UtcConverter : JsonConverter<DateTimeOffset>
    {
        private const string Format = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDateTimeOffset();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));
    }

    /// <summary><see cref="TraceRecord"/> has no public constructor: read it through a plain shape and <see cref="TraceRecord.Restore"/>.</summary>
    private sealed class TraceRecordConverter : JsonConverter<TraceRecord>
    {
        public override TraceRecord Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var raw = JsonSerializer.Deserialize<RawTraceRecord>(ref reader, options) ?? throw new JsonException("A trace record is null.");
            try
            {
                return TraceRecord.Restore(
                    raw.TraceId, raw.SpanId, raw.StartTime, raw.From, raw.To, raw.ClientMs, raw.ServerMs, raw.ServerMsSource, raw.ServerMsStatus, raw.OutsideDbMs);
            }
            catch (ArgumentException e)
            {
                throw new JsonException(e.Message, e);
            }
        }

        public override void Write(Utf8JsonWriter writer, TraceRecord value, JsonSerializerOptions options)
        {
            var raw = new RawTraceRecord(
                value.TraceId, value.SpanId, value.StartTime, value.From, value.To, value.ClientMs, value.ServerMs, value.ServerMsSource, value.ServerMsStatus, value.OutsideDbMs);
            JsonSerializer.Serialize(writer, raw, options);
        }

        private sealed record RawTraceRecord(
            string TraceId,
            string SpanId,
            DateTimeOffset StartTime,
            string From,
            string To,
            double ClientMs,
            double? ServerMs,
            ServerMsSource ServerMsSource,
            ServerMsStatus ServerMsStatus,
            double? OutsideDbMs);
    }
}
