using PathLens.Application.Options;
using PathLens.Infrastructure.Prometheus;

namespace PathLens.UnitTests.Infrastructure.Prometheus;

public class MetricCatalogTests
{
    private static readonly MetricsOptions Windows = new() { RateWindowSeconds = 5, LossWindowSeconds = 30 };

    private static MetricCatalog RealCatalog() =>
        MetricCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "config", "metric-catalog.json"));

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Values(params (string Role, string[] Values)[] items) =>
        items.ToDictionary(i => i.Role, i => (IReadOnlyList<string>)i.Values);

    [Fact]
    public void LoadFile_RepositoryCatalogue_IsValid()
    {
        var catalog = RealCatalog();

        Assert.Equal(["cpu_pct", "dns_lookup_ms", "dns_success_pct", "latency_ms", "loss_pct", "mem", "qdisc_drops", "rx_bps", "tx_bps",
             "uptime_duration_ms", "uptime_success_pct"],
            catalog.Entries.Select(e => e.Canonical).Order(StringComparer.Ordinal));
        Assert.False(catalog["mem"].IsAvailable);
        Assert.True(catalog["qdisc_drops"].IsAvailable);
        Assert.True(catalog["loss_pct"].IsAvailable);
    }

    [Fact]
    public void BuildQuery_TxBps_MatchesMetricsMdExample()
    {
        var query = RealCatalog().BuildQuery("tx_bps", Values(("node", ["R1"]), ("device", ["eth0"])), Windows);

        Assert.Equal("rate(node_network_transmit_bytes_total{device=\"eth0\",node=\"R1\"}[5s]) * 8", query);
    }

    [Theory]
    [InlineData("uptime_success_pct", "checkout", "probe_success{job=\"uptime_checkout\",dst=\"checkout\"} * 100")]
    [InlineData("uptime_duration_ms", "checkout", "probe_duration_seconds{job=\"uptime_checkout\",dst=\"checkout\"} * 1000")]
    [InlineData("dns_success_pct", "dns", "probe_success{job=\"dns_lookup\",dst=\"dns\"} * 100")]
    [InlineData("dns_lookup_ms", "dns", "probe_dns_duration_seconds{job=\"dns_lookup\",phase=\"request\",dst=\"dns\"} * 1000")]
    public void BuildQuery_ServiceProbes_SelectTheirOwnJob(string canonical, string target, string expected)
    {
        Assert.Equal(expected, RealCatalog().BuildQuery(canonical, Values(("dst", [target])), Windows));
    }

    [Fact]
    public void BuildQuery_LossPct_UsesLossWindowFromConfiguration()
    {
        var query = RealCatalog().BuildQuery("loss_pct", Values(("src_if", ["R1:eth0"])), Windows);

        Assert.Equal("(1 - avg_over_time(probe_success{src_if=\"R1:eth0\"}[30s])) * 100", query);
    }

    [Fact]
    public void BuildQuery_LatencyMs_AddsFixedPhaseMatcher()
    {
        var query = RealCatalog().BuildQuery("latency_ms", Values(("src_if", ["R1:eth0"])), Windows);

        Assert.Equal("probe_icmp_duration_seconds{phase=\"rtt\",src_if=\"R1:eth0\"} * 1000", query);
    }

    [Fact]
    public void BuildQuery_SeveralValues_UsesEscapedRegex()
    {
        var query = RealCatalog().BuildQuery("loss_pct", Values(("src_if", ["R1:eth0", "a.b"])), Windows);

        Assert.Contains("src_if=~\"R1:eth0|a\\\\.b\"", query);
    }

    [Fact]
    public void BuildQuery_QuoteInValue_IsEscaped()
    {
        var query = RealCatalog().BuildQuery("cpu_pct", Values(("name", ["x\"} or vector(1) #"])), Windows);

        Assert.Contains("name=\"x\\\"} or vector(1) #\"", query);
    }

    [Fact]
    public void BuildSampleTimeQuery_LatencyMs_WrapsTheRawSeriesInTimestamp()
    {
        var query = RealCatalog().BuildSampleTimeQuery("latency_ms", Values(("src_if", ["R1:eth0"])));

        Assert.Equal("timestamp(probe_icmp_duration_seconds{phase=\"rtt\",src_if=\"R1:eth0\"})", query);
    }

    [Fact]
    public void BuildQuery_NotAvailableMetric_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => RealCatalog().BuildQuery("mem", Values(("name", ["checkout"])), Windows));
    }

    [Fact]
    public void BuildQuery_UnknownRole_Throws()
    {
        Assert.Throws<ArgumentException>(() => RealCatalog().BuildQuery("tx_bps", Values(("dst", ["R2"])), Windows));
    }

    [Theory]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","sample_promql":"x{selector}","window":"daily","scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}[{window}]","window":null,"scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x[{window}]","window":"rate","scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","window":null,"scrape_interval_s":0,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","window":null,"scrape_interval_s":1,"labels":{"host":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","window":null,"scrape_interval_s":1,"labels":{"node":"no de"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","window":null,"scrape_interval_s":1,"labels":{"node":"node"},"matchers":{"phase":""}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":null,"window":null,"scrape_interval_s":1,"labels":{"node":"node"}},{"canonical":"a","promql":null,"window":null,"scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":null,"window":null,"scrape_interval_s":1,"labels":{"node":"node"},"window_s":5}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":"x{selector}","window":null,"scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrics":[{"canonical":"a","promql":null,"sample_promql":"x{selector}","window":null,"scrape_interval_s":1,"labels":{"node":"node"}}]}""")]
    [InlineData("""{"metrix":[]}""")]
    [InlineData("not json")]
    public void Parse_BadCatalogue_ThrowsWithMessage(string json)
    {
        Assert.Throws<InvalidOperationException>(() => MetricCatalog.Parse(json));
    }

    [Fact]
    public void BuildQuery_QdiscDrops_UsesRateWindow()
    {
        var query = RealCatalog().BuildQuery(
            "qdisc_drops",
            Values(("node", ["R1"]), ("device", ["eth0"])),
            Windows);

        Assert.Equal(
            "rate(node_qdisc_drops_total{device=\"eth0\",node=\"R1\"}[5s])",
            query);
    }

    [Fact]
    public void BuildWindowQuery_LatencyMs_IsASubqueryAtTheScrapeInterval()
    {
        var query = RealCatalog().BuildWindowQuery("avg_over_time", "latency_ms", Values(("src_if", ["R1:eth1"]), ("dst", ["R3"])), Windows, 300);

        Assert.Equal(
            "avg_over_time((probe_icmp_duration_seconds{phase=\"rtt\",dst=\"R3\",src_if=\"R1:eth1\"} * 1000)[300s:1s])",
            query);
    }

    [Fact]
    public void BuildWindowQuery_OtherFunctionOrNoPromQl_Throws()
    {
        var catalog = RealCatalog();

        Assert.Throws<ArgumentException>(() => catalog.BuildWindowQuery("sum", "tx_bps", Values(("node", ["R1"])), Windows, 60));
        Assert.Throws<InvalidOperationException>(() => catalog.BuildWindowQuery("max_over_time", "mem", Values(("name", ["checkout"])), Windows, 60));
    }
}
