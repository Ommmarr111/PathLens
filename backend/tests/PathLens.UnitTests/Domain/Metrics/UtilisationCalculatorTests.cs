using PathLens.Domain.Metrics;

namespace PathLens.UnitTests.Domain.Metrics;

public class UtilisationCalculatorTests
{
    [Fact]
    public void Calculate_HalfOfCapacity_Returns50()
    {
        // 5 Mbit/s on a 10 Mbit link (L2/L3 capacity).
        var (utilPct, status) = UtilisationCalculator.Calculate(5_000_000d, 10);

        Assert.Equal(50d, utilPct);
        Assert.Equal(ValueStatus.Ok, status);
    }

    [Fact]
    public void Calculate_AboveCapacity_IsNotCapped()
    {
        var (utilPct, status) = UtilisationCalculator.Calculate(12_000_000d, 10);

        Assert.Equal(120d, utilPct);
        Assert.Equal(ValueStatus.Ok, status);
    }

    [Fact]
    public void Calculate_Fraction_RoundsTo3DecimalsAwayFromZero()
    {
        // 12,345 bps on 10 Mbit = 0.12345 % → 0.123 (3 decimals).
        var (utilPct, _) = UtilisationCalculator.Calculate(12_345d, 10);

        Assert.Equal(0.123d, utilPct);
    }

    [Fact]
    public void Calculate_DecimalMidpoint_RoundsAwayFromZero()
    {
        // 12,350 bps on 10 Mbit = 0.1235 % → 0.124 (checked on .NET 10).
        var (utilPct, _) = UtilisationCalculator.Calculate(12_350d, 10);

        Assert.Equal(0.124d, utilPct);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Calculate_MissingOrInvalidBps_ReturnsNoData(double? bps)
    {
        var (utilPct, status) = UtilisationCalculator.Calculate(bps, 10);

        Assert.Null(utilPct);
        Assert.Equal(ValueStatus.NoData, status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Calculate_CapacityNotPositive_Throws(int capacityMbps)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UtilisationCalculator.Calculate(1_000d, capacityMbps));
    }
}
