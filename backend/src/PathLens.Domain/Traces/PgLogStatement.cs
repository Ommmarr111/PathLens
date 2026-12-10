namespace PathLens.Domain.Traces;

/// <summary>Which step of the extended query protocol a PostgreSQL log line is about.</summary>
public enum PgLogStep
{
    Parse,
    Bind,
    Execute,
}

/// <summary>
/// One line of the demo database's JSON log that carries checkout's trace comment (source B).
/// <see cref="Timestamp"/> is when PostgreSQL wrote the line, at the end of the step, with
/// millisecond precision (V19); <see cref="DurationMs"/> is the step's own duration.
/// </summary>
public sealed record PgLogLine(string TraceId, string SpanId, PgLogStep Step, double DurationMs, DateTimeOffset Timestamp);

/// <summary>
/// Turns the log lines of one span into one <see cref="ServerTimeEntry"/> (D-027, measured in BE-3):
/// checkout uses the extended protocol, so one statement is logged as <c>parse</c>, <c>bind</c> and
/// <c>execute</c>, each with its own duration.
/// <list type="bullet">
/// <item><c>server_ms</c> = the sum of the durations: the server's whole time on the statement.</item>
/// <item>Start = the earliest line's timestamp minus its duration; End = the latest timestamp.</item>
/// <item>One statement = exactly one <c>execute</c> line and at most one <c>parse</c> and one
/// <c>bind</c>. Anything else is not one statement, and the timing checks give <c>ambiguous</c>.</item>
/// </list>
/// </summary>
public static class PgLogStatement
{
    public static ServerTimeEntry Combine(IReadOnlyList<PgLogLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            throw new ArgumentException("A span without log lines is unmatched, not combined.", nameof(lines));
        }

        var first = lines[0];
        if (lines.Any(l => l.TraceId != first.TraceId || l.SpanId != first.SpanId))
        {
            throw new ArgumentException("All lines must belong to the same span.", nameof(lines));
        }

        var oneStatement = lines.Count(l => l.Step == PgLogStep.Execute) == 1
                           && lines.Count(l => l.Step == PgLogStep.Parse) <= 1
                           && lines.Count(l => l.Step == PgLogStep.Bind) <= 1;

        var start = lines.Min(l => l.Timestamp - TimeSpan.FromMilliseconds(l.DurationMs));
        var end = lines.Max(l => l.Timestamp);
        return new ServerTimeEntry(first.TraceId, first.SpanId, start, end, lines.Sum(l => l.DurationMs), oneStatement);
    }
}
