using PathLens.Domain.Metrics;
using PathLens.Domain.Reports;

namespace PathLens.UnitTests.Domain.Reports;

/// <summary>The period total of an SLA report (BE-19; Phase 2 Baseline §4.7).</summary>
public class SlaTotalTests
{
    private static readonly DateOnly First = new(2026, 12, 1);

    /// <summary>A full day at 100 %, an hour at 50 %, and a day with the lab off.</summary>
    private static readonly SlaDay[] Days =
    [
        new(First, 100, 86400, 1, 1, 60),
        new(First.AddDays(1), 50, 3600, 3, 2, 120),
        new(First.AddDays(2), null, 0, 0, 1, 600),
    ];

    [Fact]
    public void Uptime_IsWeightedByProbes_AndMttrByIncidents()
    {
        var total = SlaTotal.Of(Days, null);

        // (100 × 86400 + 50 × 3600) ÷ 90000 = 98; (60 + 2 × 120 + 600) ÷ 4 = 225
        Assert.Equal(new SlaTotal(98, 2, 4, 4, 225, null), total);
        Assert.Equal(ValueStatus.Ok, total.UptimeStatus);
    }

    [Theory]
    [InlineData(98, true)]
    [InlineData(98.001, false)]
    public void Met_ComparesWithTheTarget(double target, bool met) => Assert.Equal(met, SlaTotal.Of(Days, target).Met);

    [Fact]
    public void NoData_IsNull_NotZero_AndNeitherMetNorMissed()
    {
        var expected = new SlaTotal(null, 0, 0, 0, null, null);

        Assert.Equal(expected, SlaTotal.Of([], 99));
        Assert.Equal(expected, SlaTotal.Of([new SlaDay(First, null, 0, 0, 0, null)], 99));
        Assert.Equal(ValueStatus.NoData, expected.UptimeStatus);
    }
}
