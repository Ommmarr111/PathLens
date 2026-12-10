namespace PathLens.Domain.Traces;

/// <summary>
/// One statement in the PostgreSQL log, already tagged with the trace and span IDs from its SQL
/// comment (source B). <see cref="Start"/> and <see cref="End"/> are the statement's time inside the
/// server; how they are derived from the log timestamp and duration depends on V19 and is done by
/// the reader (<see cref="PgLogStatement"/>), not here. <see cref="IsOneStatement"/> is false when the
/// log lines of the span do not form exactly one statement (timing check 2, D-027).
/// </summary>
public sealed record ServerTimeEntry(
    string TraceId,
    string SpanId,
    DateTimeOffset Start,
    DateTimeOffset End,
    double DurationMs,
    bool IsOneStatement = true);
