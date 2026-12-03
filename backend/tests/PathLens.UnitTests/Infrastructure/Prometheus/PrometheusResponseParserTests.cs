using PathLens.Infrastructure.Errors;
using PathLens.Infrastructure.Prometheus;

namespace PathLens.UnitTests.Infrastructure.Prometheus;

public class PrometheusResponseParserTests
{
    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "prometheus", name));

    [Fact]
    public void ParseVector_Up_ReturnsLabelsTimeAndValue()
    {
        var sample = Assert.Single(PrometheusResponseParser.ParseVector(Read("query-up.json")));

        Assert.Equal("prometheus", sample.Labels["job"]);
        Assert.Equal("localhost:9090", sample.Labels["instance"]);
        Assert.Equal(1d, sample.Value);
        Assert.Equal(1796326558739L, sample.Timestamp.ToUnixTimeMilliseconds());
    }

    [Fact]
    public void ParseVector_TimestampOfUp_GivesTheSampleTimeBeforeTheEvaluationTime()
    {
        var evaluated = Assert.Single(PrometheusResponseParser.ParseVector(Read("query-timestamp-up.json")));

        // The value is the real scrape time (…558.05 s); the result's own time is when the query ran (…558.739 s).
        Assert.Equal(1796326558.05, evaluated.Value, 3);
        Assert.True(evaluated.Value < evaluated.Timestamp.ToUnixTimeMilliseconds() / 1000d);
    }

    [Fact]
    public void ParseVector_SpecialValues_AreRead()
    {
        Assert.True(double.IsNaN(Assert.Single(PrometheusResponseParser.ParseVector(Read("query-nan.json"))).Value));
        Assert.Equal(double.PositiveInfinity, Assert.Single(PrometheusResponseParser.ParseVector(Read("query-inf.json"))).Value);
        Assert.Equal(double.NegativeInfinity, PrometheusResponseParser.ParseValue("-Inf"));
    }

    [Fact]
    public void ParseVector_EmptyResult_ReturnsNoSamples()
    {
        Assert.Empty(PrometheusResponseParser.ParseVector(Read("query-empty.json")));
    }

    [Theory]
    [InlineData("query-bad-syntax.json")]
    public void ParseVector_ErrorReply_ThrowsUpstreamError(string fixture)
    {
        Assert.Throws<UpstreamErrorException>(() => PrometheusResponseParser.ParseVector(Read(fixture)));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"status":"success","data":{"resultType":"matrix","result":[]}}""")]
    [InlineData("""{"status":"success","data":{"resultType":"vector","result":[{"metric":{},"value":[1]}]}}""")]
    [InlineData("""{"status":"success","data":{"resultType":"vector","result":[{"metric":{},"value":[1,"abc"]}]}}""")]
    public void ParseVector_BadReply_ThrowsUpstreamError(string json)
    {
        Assert.Throws<UpstreamErrorException>(() => PrometheusResponseParser.ParseVector(json));
    }
}
