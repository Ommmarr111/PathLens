namespace PathLens.Domain.Traces;

/// <summary>
/// The four timing checks for source B (Baseline §7.3). <c>server_ms</c> counts as
/// <c>measured</c> only if all four pass:
/// <list type="number">
/// <item>Same call: the log entry has the span's <c>trace_id</c> and <c>span_id</c>.</item>
/// <item>One statement: exactly one entry matches the span, and it is one statement.</item>
/// <item>Inside the span: the server time falls between the span's start and end, with only the
/// log timestamp precision as tolerance.</item>
/// <item>Size: 0 &lt; server_ms ≤ client_ms, on the rounded values the API returns (D-016).</item>
/// </list>
/// "Log not reachable" (<c>source_unavailable</c>) is decided by the reader before this runs.
/// </summary>
public static class TimingValidator
{
    public static ServerTimeResult Validate(
        SpanTiming span,
        IReadOnlyList<ServerTimeEntry> candidates,
        TimeSpan logTimestampPrecision)
    {
        ArgumentNullException.ThrowIfNull(span);
        ArgumentNullException.ThrowIfNull(candidates);
        if (!span.IsValid)
        {
            // Invalid spans are skipped before this point (Baseline §4.2).
            throw new ArgumentException("The span is invalid and must be skipped, not validated.", nameof(span));
        }

        if (logTimestampPrecision < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(logTimestampPrecision), "The precision cannot be negative.");
        }

        // Check 1: same call.
        var matches = candidates
            .Where(e => string.Equals(e.TraceId, span.TraceId, StringComparison.Ordinal)
                        && string.Equals(e.SpanId, span.SpanId, StringComparison.Ordinal))
            .ToList();

        if (matches.Count == 0)
        {
            return ServerTimeResult.Unmatched;
        }

        // Check 2: one statement.
        if (matches.Count > 1 || !matches[0].IsOneStatement)
        {
            return ServerTimeResult.Ambiguous;
        }

        var entry = matches[0];

        // Check 3: inside the span.
        if (entry.End < entry.Start
            || entry.Start < span.Start - logTimestampPrecision
            || entry.End > span.End + logTimestampPrecision)
        {
            return ServerTimeResult.OutOfBounds;
        }

        // Check 4: size.
        if (!double.IsFinite(entry.DurationMs))
        {
            return ServerTimeResult.OutOfBounds;
        }

        var serverMs = Rounding.Round3(entry.DurationMs);
        if (serverMs <= 0 || serverMs > span.ClientMs)
        {
            return ServerTimeResult.OutOfBounds;
        }

        return ServerTimeResult.Measured(serverMs);
    }
}
