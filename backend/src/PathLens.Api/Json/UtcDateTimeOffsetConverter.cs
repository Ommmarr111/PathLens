using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PathLens.Api.Json;

/// <summary>
/// Writes every <see cref="DateTimeOffset"/> as UTC ending in <c>Z</c>, for example
/// <c>2026-12-10T14:03:21.512Z</c> (Guidelines §6.3). The default writer would use <c>+00:00</c>.
/// </summary>
public sealed class UtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    private const string Format = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTimeOffset();

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.UtcDateTime.ToString(Format, CultureInfo.InvariantCulture));
}
