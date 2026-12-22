using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Incidents;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Prometheus;
using PathLens.UnitTests.Infrastructure.Tempo;

namespace PathLens.UnitTests.Infrastructure.Prometheus;

public class PrometheusProbeReaderTests
{
    private static readonly DateTimeOffset End = DateTimeOffset.FromUnixTimeSeconds(1_000);

    private static PrometheusProbeReader Reader(FakeHttpHandler handler) => new(
        new PrometheusClient(new HttpClient(handler) { BaseAddress = new Uri("http://prometheus.test/") }, NullLogger<PrometheusClient>.Instance),
        Microsoft.Extensions.Options.Options.Create(new DetectionOptions()));

    private static string Matrix(params (string Name, string Values)[] series) =>
        "{\"status\":\"success\",\"data\":{\"resultType\":\"matrix\",\"result\":["
        + string.Join(',', series.Select(s => $"{{\"metric\":{{\"__name__\":\"{s.Name}\",\"job\":\"uptime_checkout\"}},\"values\":[{s.Values}]}}"))
        + "]}}";

    /// <summary>One row per scrape: the three series joined by timestamp; a scrape that misses a series is left out.</summary>
    [Fact]
    public async Task ReadAsync_JoinsTheThreeSeriesOfEachScrape()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, Matrix(
            ("probe_duration_seconds", "[998.25,\"0.0052\"],[999.25,\"0.901\"]"),
            ("probe_http_status_code", "[998.25,\"200\"],[999.25,\"0\"]"),
            ("probe_success", "[998.25,\"1\"],[999.25,\"0\"],[999.9,\"1\"]")));

        var samples = await Reader(handler).ReadAsync(End.AddSeconds(-15), End, TestContext.Current.CancellationToken);

        Assert.Equal(
            [new ProbeSample(End.AddSeconds(-1.75), true, 200, 5.2), new ProbeSample(End.AddSeconds(-0.75), false, 0, 901)],
            samples);
        Assert.Equal([true, false], samples.Select(s => s.Answered));
        var query = Uri.UnescapeDataString(Assert.Single(handler.Requests).Query);
        Assert.Equal(
            "?query={__name__=~\"probe_success|probe_http_status_code|probe_duration_seconds\",dst=\"checkout\",job=\"uptime_checkout\"}[15s]&time=1000",
            query);
    }

    [Fact]
    public async Task ReadAsync_NoSeries_IsEmpty()
    {
        Assert.Empty(await Reader(new FakeHttpHandler().Reply(HttpStatusCode.OK, Matrix())).ReadAsync(End.AddSeconds(-15), End, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReadAsync_VectorReply_IsAnUpstreamError()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, "{\"status\":\"success\",\"data\":{\"resultType\":\"vector\",\"result\":[]}}");

        await Assert.ThrowsAsync<UpstreamErrorException>(() => Reader(handler).ReadAsync(End.AddSeconds(-15), End, TestContext.Current.CancellationToken));
    }
}
