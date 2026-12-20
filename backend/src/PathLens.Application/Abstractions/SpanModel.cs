namespace PathLens.Application.Abstractions;

/// <summary>
/// One span as read from Tempo (Guidelines §9.3). IDs are lowercase hex (32 digits for a trace,
/// 16 for a span). Times are Unix nanoseconds. <see cref="Attributes"/> holds the span's own
/// attributes as text; <see cref="ServiceName"/> comes from the resource attribute <c>service.name</c>.
/// <see cref="IsError"/> is true when the span status code is ERROR.
/// </summary>
public sealed record SpanModel(
    string TraceId,
    string SpanId,
    string? ParentSpanId,
    SpanKind Kind,
    long StartNs,
    long EndNs,
    string? ServiceName,
    IReadOnlyDictionary<string, string> Attributes,
    bool IsError = false);
