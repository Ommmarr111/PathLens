using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Tempo;

namespace PathLens.UnitTests.Infrastructure.Tempo;

public class TempoClientTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1_796_323_500);

    private static TempoClient Client(FakeHttpHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://tempo.test:3200/") }, NullLogger<TempoClient>.Instance);

    private static HttpRequestException ConnectionRefused() =>
        new(HttpRequestError.ConnectionError, "Connection refused");

    [Fact]
    public async Task SearchAsync_BuildsTraceQlQueryOnWholeSeconds()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, "{}");

        await Client(handler).SearchAsync("checkout", Start, Start.AddSeconds(60).AddMilliseconds(1), 20, CancellationToken.None);

        var uri = Assert.Single(handler.Requests);
        Assert.Equal("/api/search", uri.AbsolutePath);
        var query = Uri.UnescapeDataString(uri.Query);
        Assert.Contains("q={ resource.service.name = \"checkout\" }", query);
        Assert.Contains("start=1796323500", query);
        Assert.Contains("end=1796323561", query); // rounded up to the next whole second
        Assert.Contains("limit=20", query);
    }

    [Fact]
    public async Task SearchAsync_QuoteInServiceName_IsEscaped()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, "{}");

        await Client(handler).SearchAsync("a\"b", Start, Start, 1, CancellationToken.None);

        Assert.Contains("\"a\\\"b\"", Uri.UnescapeDataString(handler.Requests[0].Query));
    }

    [Fact]
    public async Task GetTraceAsync_UsesV2Endpoint()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, "{\"trace\":{}}");

        var body = await Client(handler).GetTraceAsync("0178606d23d05897322ff122e95c8e6e", CancellationToken.None);

        Assert.Equal("{\"trace\":{}}", body);
        Assert.Equal("/api/v2/traces/0178606d23d05897322ff122e95c8e6e", handler.Requests[0].AbsolutePath);
    }

    [Fact]
    public async Task GetTraceAsync_NotFound_ReturnsNull()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.NotFound);

        Assert.Null(await Client(handler).GetTraceAsync("0178606d23d05897322ff122e95c8e6e", CancellationToken.None));
    }

    [Fact]
    public async Task SearchAsync_NotFound_ThrowsUpstreamError()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.NotFound);

        await Assert.ThrowsAsync<UpstreamErrorException>(
            () => Client(handler).SearchAsync("checkout", Start, Start, 1, CancellationToken.None));
    }

    [Fact]
    public async Task Send_ConnectionFailsOnce_RetriesAndSucceeds()
    {
        var handler = new FakeHttpHandler().Throw(ConnectionRefused()).Reply(HttpStatusCode.OK, "{}");

        var body = await Client(handler).SearchAsync("checkout", Start, Start, 1, CancellationToken.None);

        Assert.Equal("{}", body);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Send_ConnectionFailsTwice_ThrowsUnavailable()
    {
        var handler = new FakeHttpHandler().Throw(ConnectionRefused()).Throw(ConnectionRefused());

        var e = await Assert.ThrowsAsync<UpstreamUnavailableException>(
            () => Client(handler).SearchAsync("checkout", Start, Start, 1, CancellationToken.None));

        Assert.Equal("Tempo", e.Upstream);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Send_Timeout_ThrowsTimeoutWithoutRetry()
    {
        var handler = new FakeHttpHandler().Throw(new TaskCanceledException("timeout", new TimeoutException()));

        await Assert.ThrowsAsync<UpstreamTimeoutException>(
            () => Client(handler).GetTraceAsync("0178606d23d05897322ff122e95c8e6e", CancellationToken.None));

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Send_ErrorStatus_ThrowsUpstreamError(HttpStatusCode status)
    {
        var handler = new FakeHttpHandler().Reply(status, "boom");

        await Assert.ThrowsAsync<UpstreamErrorException>(
            () => Client(handler).GetTraceAsync("0178606d23d05897322ff122e95c8e6e", CancellationToken.None));
    }

    [Fact]
    public async Task Send_CallerCancels_IsNotATimeout()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Client(new FakeHttpHandler()).SearchAsync("checkout", Start, Start, 1, cts.Token));
    }
}
