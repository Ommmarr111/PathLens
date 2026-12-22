using System.Globalization;

namespace PathLens.Application.Common;

/// <summary>The required <c>from_day</c> and <c>to_day</c> query parameters: UTC days as <c>yyyy-MM-dd</c>, both included.</summary>
public sealed record DayRange(DateOnly From, DateOnly To)
{
    public static Result<DayRange> Resolve(string? fromDay, string? toDay, int maxDays)
    {
        var errors = new Dictionary<string, string[]>();
        var from = Parse("from_day", fromDay, errors);
        var to = Parse("to_day", toDay, errors);
        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        if (to < from)
        {
            return Invalid("to_day must not be before from_day.");
        }

        return to.DayNumber - from.DayNumber + 1 > maxDays
            ? Invalid($"The range can be at most {maxDays} days.")
            : new DayRange(from, to);
    }

    private static DateOnly Parse(string name, string? text, Dictionary<string, string[]> errors)
    {
        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            errors[name] = ["must be a day as yyyy-MM-dd"];
        }

        return day;
    }

    private static Error Invalid(string detail) => new(ErrorCodes.InvalidTimeRange, "Invalid time range", detail);
}
