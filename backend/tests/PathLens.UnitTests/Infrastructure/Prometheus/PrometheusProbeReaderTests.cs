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

        var samples = await Reader(handler).ReadAsync("checkout", End.AddSeconds(-15), End, TestContext.Current.CancellationToken);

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
        Assert.Empty(await Reader(new FakeHttpHandler().Reply(HttpStatusCode.OK, Matrix())).ReadAsync("checkout", End.AddSeconds(-15), End, TestContext.Current.CancellationToken));
    }

    /// <summary>86 400 probes with 432 failures: 99.5 %.</summary>
    [Fact]
    public async Task ReadUptimeAsync_ShareOfTheProbesInTheRange()
    {
        static string Vector(string value) => $"{{\"status\":\"success\",\"data\":{{\"resultType\":\"vector\",\"result\":[{{\"metric\":{{}},\"value\":[1000,\"{value}\"]}}]}}}}";
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, Vector("0.995")).Reply(HttpStatusCode.OK, Vector("86400"));

        var reading = await Reader(handler).ReadUptimeAsync("checkout", End.AddDays(-1), End, TestContext.Current.CancellationToken);

        Assert.Equal(99.5, reading.SuccessPct!.Value, 9);
        Assert.Equal(86400, reading.Samples);
        Assert.Equal(
            ["avg_over_time(probe_success{dst=\"checkout\",job=\"uptime_checkout\"}[86400s])", "count_over_time(probe_success{dst=\"checkout\",job=\"uptime_checkout\"}[86400s])"],
            handler.Requests.Select(r => Uri.UnescapeDataString(r.Query)["?query=".Length..^"&time=1000".Length]));
    }

    [Fact]
    public async Task ReadUptimeAsync_NoProbes_IsNull()
    {
        const string empty = "{\"status\":\"success\",\"data\":{\"resultType\":\"vector\",\"result\":[]}}";
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, empty).Reply(HttpStatusCode.OK, empty);

        var reading = await Reader(handler).ReadUptimeAsync("database", End.AddDays(-1), End, TestContext.Current.CancellationToken);

        Assert.Null(reading.SuccessPct);
        Assert.Equal(0, reading.Samples);
    }

    [Fact]
    public async Task ReadAsync_VectorReply_IsAnUpstreamError()
    {
        var handler = new FakeHttpHandler().Reply(HttpStatusCode.OK, "{\"status\":\"success\",\"data\":{\"resultType\":\"vector\",\"result\":[]}}");

        await Assert.ThrowsAsync<UpstreamErrorException>(() => Reader(handler).ReadAsync("checkout", End.AddSeconds(-15), End, TestContext.Current.CancellationToken));
    }
}
