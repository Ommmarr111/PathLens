using System.Text.Json;
using System.Text.Json.Serialization;

namespace PathLens.Api.Json;

/// <summary>
/// The one place where the API's JSON format is set (Guidelines §6.3): snake_case names,
/// snake_case enum strings, nulls always written, times in UTC with <c>Z</c>.
/// </summary>
public static class JsonSetup
{
    public static void Apply(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        options.Converters.Add(new UtcDateTimeOffsetConverter());
    }
}
