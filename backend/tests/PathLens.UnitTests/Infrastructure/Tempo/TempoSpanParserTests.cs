using PathLens.Application.Abstractions;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Tempo;

namespace PathLens.UnitTests.Infrastructure.Tempo;

public class TempoSpanParserTests
{
    [Fact]
    public void ParseSearch_RecordedReply_ReturnsFivePaddedTraceIds()
    {
        var ids = TempoSpanParser.ParseSearch(Fixture.Read("search-checkout.json"));

        Assert.Equal(5, ids.Count);
        Assert.All(ids, id => Assert.Matches("^[0-9a-f]{32}$", id));
        // Tempo wrote this one with 31 digits (leading zero dropped).
        Assert.Equal("0178606d23d05897322ff122e95c8e6e", ids[0]);
    }

    [Fact]
    public void ParseSearch_NoTraces_ReturnsEmpty()
    {
        Assert.Empty(TempoSpanParser.ParseSearch("""{"traces":[],"metrics":{}}"""));
        Assert.Empty(TempoSpanParser.ParseSearch("""{"metrics":{}}"""));
    }

    [Fact]
    public void ParseTrace_PostCheckout_ReturnsServerAndTwoDbClientSpans()
    {
        var spans = TempoSpanParser.ParseTrace(Fixture.Read("trace-v2-post-checkout.json"));

        Assert.Equal(3, spans.Count);
        var server = Assert.Single(spans, s => s.Kind == SpanKind.Server);
        var db = spans.Where(s => s.Kind == SpanKind.Client).ToList();
        Assert.Equal(2, db.Count);

        Assert.All(spans, s =>
        {
            Assert.Equal("0178606d23d05897322ff122e95c8e6e", s.TraceId);
            Assert.Equal("checkout", s.ServiceName);
            Assert.True(s.EndNs > s.StartNs);
        });
        Assert.Null(server.ParentSpanId);
        Assert.All(db, s => Assert.Equal(server.SpanId, s.ParentSpanId));
    }

    [Fact]
    public void ParseTrace_DbClientSpan_HasIdsTimesAndAttributes()
    {
        var spans = TempoSpanParser.ParseTrace(Fixture.Read("trace-v2-post-checkout.json"));

        // The SELECT span. Its base64 ID "N6pp3QS0yfc=" is the search reply's "37aa69dd04b4c9f7".
        var select = spans.Single(s => s.SpanId == "37aa69dd04b4c9f7");
        Assert.Equal("3fe6cc115d4181bf", select.ParentSpanId);
        Assert.Equal(1796323528271753800L, select.StartNs);
        Assert.Equal(1796323528272320000L, select.EndNs);
        Assert.Equal("postgresql", select.Attributes["db.system.name"]);
        Assert.Equal("SELECT", select.Attributes["db.operation.name"]);
        Assert.Equal("demo-db", select.Attributes["server.address"]);
        Assert.Equal("5432", select.Attributes["server.port"]);
    }

    [Fact]
    public void ParseTrace_GetProducts_ReturnsOneDbClientSpan()
    {
        var spans = TempoSpanParser.ParseTrace(Fixture.Read("trace-v2-get-products.json"));

        Assert.Equal(2, spans.Count);
        Assert.Single(spans, s => s.Kind == SpanKind.Client && s.Attributes.ContainsKey("db.system.name"));
    }

    [Fact]
    public void ParseTrace_UnknownTrace_ReturnsEmpty()
    {
        // V16: Tempo 2.10.1 answers 200 with an empty trace.
        Assert.Empty(TempoSpanParser.ParseTrace(Fixture.Read("trace-v2-unknown.json")));
    }

    [Fact]
    public void ParseTrace_HexIdsAndNumericKind_AreAccepted()
    {
        const string json = """
            {"trace":{"resourceSpans":[{"resource":{"attributes":[]},"scopeSpans":[{"spans":[
              {"traceId":"0123456789abcdef0123456789ABCDEF","spanId":"0123456789abcdef","kind":3,
               "startTimeUnixNano":10,"endTimeUnixNano":"20",
               "attributes":[{"key":"n","value":{"intValue":7}},{"key":"b","value":{"boolValue":true}}]}]}]}]}}
            """;

        var span = Assert.Single(TempoSpanParser.ParseTrace(json));

        Assert.Equal("0123456789abcdef0123456789abcdef", span.TraceId);
        Assert.Equal(SpanKind.Client, span.Kind);
        Assert.Null(span.ParentSpanId);
        Assert.Null(span.ServiceName);
        Assert.Equal(10, span.StartNs);
        Assert.Equal(20, span.EndNs);
        Assert.Equal("7", span.Attributes["n"]);
        Assert.Equal("true", span.Attributes["b"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"trace":{"resourceSpans":[{"scopeSpans":[{"spans":[{"spanId":"N6pp3QS0yfc="}]}]}]}}""")]
    [InlineData("""{"trace":{"resourceSpans":[{"scopeSpans":[{"spans":[{"traceId":"AAEC","spanId":"N6pp3QS0yfc=","startTimeUnixNano":"1","endTimeUnixNano":"2"}]}]}]}}""")]
    public void ParseTrace_BadReply_ThrowsUpstreamError(string json)
    {
        Assert.Throws<UpstreamErrorException>(() => TempoSpanParser.ParseTrace(json));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"traces":[{"traceID":"xyz"}]}""")]
    [InlineData("""{"traces":[{"traceID":"0123456789abcdef0123456789abcdef0"}]}""")]
    public void ParseSearch_BadReply_ThrowsUpstreamError(string json)
    {
        Assert.Throws<UpstreamErrorException>(() => TempoSpanParser.ParseSearch(json));
    }

    [Theory]
    [InlineData("\"status\":{\"code\":2}", true)]
    [InlineData("\"status\":{\"code\":\"STATUS_CODE_ERROR\"}", true)]
    [InlineData("\"status\":{\"code\":\"STATUS_CODE_OK\"}", false)]
    [InlineData("\"status\":{}", false)]
    [InlineData("\"x\":0", false)]
    public void ParseTrace_SpanStatus_ErrorOnlyForCodeError(string status, bool isError)
    {
        var json = """{"trace":{"resourceSpans":[{"scopeSpans":[{"spans":[{"traceId":"0123456789abcdef0123456789abcdef","spanId":"0123456789abcdef","startTimeUnixNano":1,"endTimeUnixNano":2,"""
                   + status + "}]}]}]}}";

        Assert.Equal(isError, Assert.Single(TempoSpanParser.ParseTrace(json)).IsError);
    }
}
