using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using PathLens.Domain.Evidence;

namespace PathLens.Infrastructure.Evidence;

/// <summary>
/// The bundle's JSON text (Guidelines Phase 2 Addendum §3: bundle JSON is written in Infrastructure). Same format as the
/// API: snake_case names and enum values, nulls written, times in UTC ending in <c>Z</c>.
/// </summary>
public static class BundleJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false),
            new UtcConverter(),
        },
    };

    public static string Serialize(EvidenceBundle bundle) => JsonSerializer.Serialize(bundle, Options);

    private sealed class UtcConverter : JsonConverter<DateTimeOffset>
    {
        private const string Format = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDateTimeOffset();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));
    }
}
