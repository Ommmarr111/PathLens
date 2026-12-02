using System.Diagnostics;

namespace Checkout.Tracing;

/// <summary>
/// The comment put at the start of every SQL statement so a PostgreSQL log entry can be matched to its
/// DB CLIENT span (Baseline §4.2, Guidelines §14): <c>/* pathlens trace_id=&lt;32 hex&gt; span_id=&lt;16 hex&gt; */</c>.
/// </summary>
public static class SqlComment
{
    public static string Prepend(string commandText, ActivityTraceId traceId, ActivitySpanId spanId) =>
        $"/* pathlens trace_id={traceId.ToHexString()} span_id={spanId.ToHexString()} */ {commandText}";
}
