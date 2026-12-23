namespace PathLens.Application.Common;

/// <summary>The <c>start</c> and <c>end</c> query parameters of the Phase 2 endpoints (Phase 2 Baseline §5).</summary>
public sealed record QueryRange(DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>Both given or both omitted (then the last <paramref name="defaultLength"/>), end after start, at most <paramref name="maxLength"/>.</summary>
    public static Result<QueryRange> Resolve(
        DateTimeOffset? start, DateTimeOffset? end, DateTimeOffset now, TimeSpan defaultLength, TimeSpan maxLength)
    {
        if (start.HasValue != end.HasValue)
        {
            return Invalid("Give both start and end, or neither.");
        }

        var to = end ?? now;
        var from = start ?? to - defaultLength;
        if (to <= from)
        {
            return Invalid("end must be after start.");
        }

        return to - from > maxLength
            ? Invalid($"The range can be at most {maxLength.TotalDays:0} days.")
            : new QueryRange(from, to);
    }

    private static Error Invalid(string detail) => new(ErrorCodes.InvalidTimeRange, "Invalid time range", detail);
}
