using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Prometheus;

namespace PathLens.IntegrationTests.Prometheus;

/// <summary>
/// The Prometheus client against a real Prometheus (CI job "Prometheus client", <c>PROMETHEUS_URL</c>).
/// Left out of the other test runs with <c>--filter "Category!=LivePrometheus"</c>; never skipped.
/// </summary>
[Trait("Category", "LivePrometheus")]
public class LivePrometheusTests
{
    private static PrometheusClient Client()
    {
        var url = Environment.GetEnvironmentVariable("PROMETHEUS_URL")
            ?? throw new InvalidOperationException("PROMETHEUS_URL is not set: this test needs a running Prometheus.");
        var http = new HttpClient { BaseAddress = new Uri(url.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(5) };
        return new PrometheusClient(http, NullLogger<PrometheusClient>.Instance);
    }

    [Fact]
    public async Task IsReadyAsync_RunningPrometheus_ReturnsTrue()
    {
        Assert.True(await Client().IsReadyAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task QueryAsync_Up_ReturnsTheSelfScrapeSeries()
    {
        var samples = await Client().QueryAsync("up", null, TestContext.Current.CancellationToken);

        var self = Assert.Single(samples, s => s.Labels.GetValueOrDefault("job") == "prometheus");
        Assert.Equal(1d, self.Value);
        Assert.Equal("up", self.Labels["__name__"]);
        Assert.InRange(self.Timestamp, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task QueryAsync_SpecialValues_AreRead()
    {
        var nan = Assert.Single(await Client().QueryAsync("vector(0) / 0", null, TestContext.Current.CancellationToken));
        var inf = Assert.Single(await Client().QueryAsync("vector(1) / 0", null, TestContext.Current.CancellationToken));

        Assert.True(double.IsNaN(nan.Value));
        Assert.Equal(double.PositiveInfinity, inf.Value);
    }

    [Fact]
    public async Task QueryAsync_AtGivenTime_UsesThatTime()
    {
        var at = DateTimeOffset.UtcNow.AddSeconds(-10);

        var sample = Assert.Single(await Client().QueryAsync("vector(1)", at, TestContext.Current.CancellationToken));

        Assert.Equal(at.ToUnixTimeMilliseconds(), sample.Timestamp.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task QueryAsync_BadPromQl_ThrowsUpstreamError()
    {
        await Assert.ThrowsAsync<UpstreamErrorException>(
            () => Client().QueryAsync("up{", null, TestContext.Current.CancellationToken));
    }

    /// <summary>The detector's range selector (BE-12) on a real Prometheus: stored samples in the asked range, oldest first.</summary>
    [Fact]
    public async Task QuerySamplesAsync_Up_ReturnsTheStoredSamples()
    {
        var end = DateTimeOffset.UtcNow;

        var series = await Client().QuerySamplesAsync("{__name__=~\"up|no_such_metric\",job=\"prometheus\"}[60s]", end, TestContext.Current.CancellationToken);

        var up = Assert.Single(series);
        Assert.Equal("up", up.Labels["__name__"]);
        Assert.NotEmpty(up.Points);
        Assert.All(up.Points, p => Assert.InRange(p.Timestamp, end.AddSeconds(-61), end));
        Assert.Equal(up.Points.OrderBy(p => p.Timestamp), up.Points);
    }

    /// <summary>The window subqueries of the evidence builder run on a real Prometheus (its own <c>up</c> series).</summary>
    [Fact]
    public async Task WindowReader_UpOfPrometheusItself_MeanMaxAndShare()
    {
        const string catalogJson = """
            {"metrics":[{"canonical":"up","promql":"up{selector}","sample_promql":"up{selector}","window":null,
              "scrape_interval_s":1,"matchers":{},"labels":{"name":"job"}}]}
            """;
        var reader = new PrometheusWindowReader(
            Client(), MetricCatalog.Parse(catalogJson), Microsoft.Extensions.Options.Options.Create(new PathLens.Application.Options.MetricsOptions()));
        var end = DateTimeOffset.UtcNow;

        var result = await reader.ReadWindowAsync(
            "up",
            [new Dictionary<string, string> { ["name"] = "prometheus" }, new Dictionary<string, string> { ["name"] = "no-such-job" }],
            end.AddSeconds(-60),
            end,
            TestContext.Current.CancellationToken);

        Assert.True(result.Available);
        var (self, none) = (result.Readings[0], result.Readings[1]);
        Assert.Equal(1d, self.Mean);
        Assert.Equal(1d, self.Max);
        Assert.InRange(self.PresentShare, 0.01, 1);
        Assert.Equal(PathLens.Application.Abstractions.WindowReading.None, none);
    }
}
