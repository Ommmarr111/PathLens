using PathLens.Application.Common;

namespace PathLens.Application.Abstractions;

/// <summary>
/// Reads spans from the trace store (Tempo, Baseline §7.2). Problems with the store are exceptions
/// (503 / 504 / 502, edge case 8); an unknown trace is an expected result (edge case 10).
/// </summary>
public interface ITraceReader
{
    /// <summary>
    /// All spans of the traces of <paramref name="service"/> in the time range, at most
    /// <paramref name="traceLimit"/> traces.
    /// </summary>
    Task<IReadOnlyList<SpanModel>> GetSpansAsync(
        string service, DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken);

    /// <summary>All spans of one trace, or <c>unknown_trace</c>.</summary>
    Task<Result<IReadOnlyList<SpanModel>>> GetTraceAsync(string traceId, CancellationToken cancellationToken);
}
