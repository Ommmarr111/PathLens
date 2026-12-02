using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using Checkout.Tracing;

namespace Checkout.Tests;

/// <summary>One DB CLIENT span per SQL statement, with the attributes in <c>/contracts/span-attributes.md</c>.</summary>
[Collection(CheckoutAppCollection.Name)]
public sealed class TracingTests(CheckoutAppFixture fixture) : IDisposable
{
    private readonly ConcurrentQueue<Activity> _spans = new();
    private ActivityListener? _listener;

    [Fact]
    public async Task GetProducts_OneStatement_RecordsOneClientSpan()
    {
        using var client = fixture.CreateClient();
        Listen();

        await client.GetStringAsync("/products", TestContext.Current.CancellationToken);

        var span = Assert.Single(_spans);
        AssertDatabaseSpan(span, "SELECT");
    }

    [Fact]
    public async Task PostCheckout_TwoStatements_RecordsTwoClientSpansWithSameParent()
    {
        using var client = fixture.CreateClient();
        Listen();

        using var response = await client.PostAsJsonAsync(
            "/checkout",
            new { product_id = 2, quantity = 1 },
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        var spans = _spans.OrderBy(s => s.StartTimeUtc).ToList();
        Assert.Equal(2, spans.Count);
        AssertDatabaseSpan(spans[0], "SELECT");
        AssertDatabaseSpan(spans[1], "INSERT");

        // Both statements belong to the same request, and neither span is nested in the other.
        Assert.Equal(spans[0].TraceId, spans[1].TraceId);
        Assert.Equal(spans[0].ParentSpanId, spans[1].ParentSpanId);
        Assert.NotEqual(spans[0].SpanId, spans[1].ParentSpanId);
    }

    public void Dispose() => _listener?.Dispose();

    private void Listen()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == DatabaseTracing.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _spans.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private static void AssertDatabaseSpan(Activity span, string operation)
    {
        Assert.Equal(ActivityKind.Client, span.Kind);
        Assert.Equal("postgresql", span.GetTagItem("db.system.name"));
        Assert.Equal(operation, span.GetTagItem("db.operation.name"));
        Assert.NotNull(span.GetTagItem("server.address"));
        Assert.NotNull(span.GetTagItem("server.port"));

        // The span records the statement as written by the app, without the trace comment.
        var text = Assert.IsType<string>(span.GetTagItem("db.query.text"));
        Assert.DoesNotContain("pathlens trace_id", text);
        Assert.True(span.Duration > TimeSpan.Zero);
    }
}
