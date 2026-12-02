using System.Diagnostics;
using Checkout.Tracing;

namespace Checkout.Tests;

/// <summary>The SQL comment format from Guidelines §14. Needs no database.</summary>
public class SqlCommentTests
{
    [Fact]
    public void Prepend_Statement_AddsTraceAndSpanIdAtStart()
    {
        var traceId = ActivityTraceId.CreateFromString("4bf92f3577b34da6a3ce929d0e0e4736");
        var spanId = ActivitySpanId.CreateFromString("00f067aa0ba902b7");

        var text = SqlComment.Prepend("SELECT 1", traceId, spanId);

        Assert.Equal(
            "/* pathlens trace_id=4bf92f3577b34da6a3ce929d0e0e4736 span_id=00f067aa0ba902b7 */ SELECT 1",
            text);
    }
}
