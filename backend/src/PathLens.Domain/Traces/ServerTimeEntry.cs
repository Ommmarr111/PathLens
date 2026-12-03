namespace PathLens.Domain.Traces;

/// <summary>
/// One statement in the PostgreSQL log, already tagged with the trace and span IDs from its SQL
/// comment (source B). <see cref="Start"/> and <see cref="End"/> are the statement's time inside the
/// server; how they are derived from the log timestamp and duration depends on V19 and is done by
/// the reader, not here.
/// </summary>
public sealed record ServerTimeEntry(
    string TraceId,
    string SpanId,
    DateTimeOffset Start,
    DateTimeOffset End,
    double DurationMs);
