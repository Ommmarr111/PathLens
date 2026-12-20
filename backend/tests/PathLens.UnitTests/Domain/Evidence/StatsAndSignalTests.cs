using PathLens.Domain.Evidence;
using PathLens.Domain.Metrics;

namespace PathLens.UnitTests.Domain.Evidence;

public class StatsAndSignalTests
{
    [Fact]
    public void Stats_NearestRank_P50P95MaxAndErrors()
    {
        var values = Enumerable.Range(1, 20).Select(i => (Value: i * 1.0001, IsError: i % 5 == 0)).Reverse().ToList();

        var stats = Stats.Of(values);

        // n = 20: p50 = rank 10, p95 = rank 19.
        Assert.Equal(new Stats(20, 4, 10.001, 19.002, 20.002), stats);
    }

    [Fact]
    public void Stats_OneValue_IsEveryPercentile()
    {
        Assert.Equal(new Stats(1, 0, 3.5, 3.5, 3.5), Stats.Of([(3.5, false)]));
    }

    [Fact]
    public void Stats_NoValues_CountZeroAndNulls()
    {
        Assert.Equal(new Stats(0, 0, null, null, null), Stats.Of([]));
    }

    [Fact]
    public void Signal_BothMeans_OkAndRounded()
    {
        Assert.Equal(new Signal(0.4, 100.123, 102.1, ValueStatus.Ok), Signal.Of(0.4, 100.12345, 102.1));
    }

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(1.0, null)]
    [InlineData(double.NaN, 1.0)]
    [InlineData(1.0, -2.0)]
    [InlineData(double.PositiveInfinity, 1.0)]
    public void Signal_MissingOrBadMean_NoDataWithTheKnownValues(double? baseline, double? current)
    {
        var signal = Signal.Of(baseline, current, 5);

        Assert.Equal(ValueStatus.NoData, signal.Status);
        Assert.Equal(5, signal.Max);
        Assert.True(signal.Baseline is null || signal.Current is null);
    }
}
