using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Infrastructure.Tempo;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Infrastructure.Tempo;

public class TempoTraceReaderTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1_796_323_500);

    private static TempoTraceReader Reader(FakeHttpHandler handler) => new(
        new TempoClient(new HttpClient(handler) { BaseAddress = new Uri("http://tempo.test:3200/") }, NullLogger<TempoClient>.Instance),
        MsOptions.Create(new TempoOptions { BaseUrl = "http://tempo.test:3200", ServiceName = "checkout" }));

    [Fact]
    public async Task GetSpansAsync_SearchThenEachTrace_ReturnsAllSpans()
    {
        const string search = """{"traces":[{"traceID":"178606d23d05897322ff122e95c8e6e"},{"traceID":"4334a2fd6ec963ed06dec33b56ce3f71"}]}""";
        var handler = new FakeHttpHandler()
            .Reply(HttpStatusCode.OK, search)
            .Reply(HttpStatusCode.OK, Fixture.Read("trace-v2-post-checkout.json"))
            .Reply(HttpStatusCode.OK, Fixture.Read("trace-v2-get-products.json"));

        var spans = await Reader(handler).GetSpansAsync(Start, Start.AddMinutes(15), 20, CancellationToken.None);

        Assert.Equal(5, spans.Count);
        Assert.Equal("/api/v2/traces/0178606d23d05897322ff122e95c8e6e", handler.Requests[1].AbsolutePath);
        Assert.Equal("/api/v2/traces/4334a2fd6ec963ed06dec33b56ce3f71", handler.Requests[2].AbsolutePath);
    }

    [Fact]
    public async Task GetSpansAsync_TraceGoneBetweenCalls_IsLeftOut()
    {
        const string search = """{"traces":[{"traceID":"178606d23d05897322ff122e95c8e6e"}]}""";
        var handler = new FakeHttpHandler()
            .Reply(HttpStatusCode.OK, search)
            .Reply(HttpStatusCode.OK, Fixture.Read("trace-v2-unknown.json"));

        Assert.Empty(await Reader(handler).GetSpansAsync(Start, Start, 20, CancellationToken.None));
    }

    [Fact]
    public async Task GetTraceAsync_Known_ReturnsSpans()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, Fixture.Read("trace-v2-get-products.json"));

        var result = await Reader(handler).GetTraceAsync("4334a2fd6ec963ed06dec33b56ce3f71", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{\"trace\":{},\"metrics\":{}}")]
    [InlineData(HttpStatusCode.NotFound, "")]
    public async Task GetTraceAsync_Unknown_ReturnsUnknownTrace(HttpStatusCode status, string body)
    {
        var handler = new FakeHttpHandler().Reply(status, body);

        var result = await Reader(handler).GetTraceAsync("00000000000000000000000000000001", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.UnknownTrace, result.Error.Code);
    }
}
