using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Options;
using PathLens.Infrastructure.Prometheus;
using PathLens.UnitTests.Infrastructure.Tempo;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Infrastructure.Prometheus;

public class PrometheusMetricsReaderTests
{
    private static MetricCatalog Catalog() =>
        MetricCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config", "metric-catalog.json"));

    private static PrometheusMetricsReader Reader(FakeHttpHandler handler) => new(
        new PrometheusClient(new HttpClient(handler) { BaseAddress = new Uri("http://prometheus.test/") }, NullLogger<PrometheusClient>.Instance),
        Catalog(),
        MsOptions.Create(new MetricsOptions()));

    private static string Vector(params (string Labels, double Time, string Value)[] series) =>
        "{\"status\":\"success\",\"data\":{\"resultType\":\"vector\",\"result\":["
        + string.Join(',', series.Select(s => $"{{\"metric\":{s.Labels},\"value\":[{s.Time},\"{s.Value}\"]}}"))
        + "]}}";

    [Fact]
    public async Task ReadAsync_MapsSeriesToTargetsAndReadsSampleTime()
    {
        var handler = new FakeHttpHandler()
            .Reply(HttpStatusCode.OK, Vector(
                ("{\"node\":\"R1\",\"device\":\"eth0\"}", 1000.5, "8400000"),
                ("{\"node\":\"R1\",\"device\":\"lo\"}", 1000.5, "5")))
            .Reply(HttpStatusCode.OK, Vector(("{\"node\":\"R1\",\"device\":\"eth0\"}", 1000.5, "999.25")));

        var result = await Reader(handler).ReadAsync(
            "tx_bps",
            [
                new Dictionary<string, string> { ["node"] = "R1", ["device"] = "eth0" },
                new Dictionary<string, string> { ["node"] = "R2", ["device"] = "eth1" },
            ],
            CancellationToken.None);

        Assert.True(result.Available);
        Assert.Equal(1, result.ScrapeIntervalSeconds);
        Assert.Equal(8_400_000, result.Readings[0].Value);
        Assert.Equal(999_250, result.Readings[0].SampleTime!.Value.ToUnixTimeMilliseconds());
        Assert.Equal(new PathLens.Application.Abstractions.MetricReading(null, null), result.Readings[1]);

        var queries = handler.Requests.Select(r => Uri.UnescapeDataString(r.Query)).ToList();
        Assert.Contains(queries, q => q.Contains("rate(node_network_transmit_bytes_total{device=~\"eth0|eth1\",node=~\"R1|R2\"}[5s]) * 8"));
        Assert.Contains(queries, q => q.Contains("timestamp(node_network_transmit_bytes_total{device=~\"eth0|eth1\",node=~\"R1|R2\"})"));
    }

    [Fact]
    public async Task ReadAsync_QdiscDrops_ReadsValueAndSampleTime()
    {
        var handler = new FakeHttpHandler()
            .Reply(HttpStatusCode.OK, Vector(
                ("{\"node\":\"R1\",\"device\":\"eth0\"}", 1000.5, "12")))
            .Reply(HttpStatusCode.OK, Vector(
                ("{\"node\":\"R1\",\"device\":\"eth0\"}", 1000.5, "999.25")));

        var result = await Reader(handler).ReadAsync(
            "qdisc_drops",
            [new Dictionary<string, string> { ["node"] = "R1", ["device"] = "eth0" }],
            CancellationToken.None);

        Assert.True(result.Available);
        Assert.Equal(1, result.ScrapeIntervalSeconds);
        Assert.Equal(12, result.Readings[0].Value);
        Assert.Equal(
            999250,
            result.Readings[0].SampleTime!.Value.ToUnixTimeMilliseconds());

        var queries = handler.Requests.Select(r => Uri.UnescapeDataString(r.Query)).ToList();

        Assert.Contains(queries, q =>
            q.Contains("rate(node_qdisc_drops_total{device=\"eth0\",node=\"R1\"}[5s])"));

        Assert.Contains(queries, q =>
            q.Contains("timestamp(node_qdisc_drops_total{device=\"eth0\",node=\"R1\"})"));
    }
}
