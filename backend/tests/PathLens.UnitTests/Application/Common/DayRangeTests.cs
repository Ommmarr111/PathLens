using PathLens.Application.Common;

namespace PathLens.UnitTests.Application.Common;

public class DayRangeTests
{
    [Fact]
    public void BothDaysAreIncluded_AndCountForTheLimit()
    {
        var range = DayRange.Resolve("2026-12-01", "2026-12-03", 3);

        Assert.Equal(new DayRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3)), range.Value);
        Assert.Equal(ErrorCodes.InvalidTimeRange, DayRange.Resolve("2026-12-01", "2026-12-04", 3).Error.Code);
    }

    [Theory]
    [InlineData(null, "2026-12-01", "from_day")]
    [InlineData("2026-12-01", null, "to_day")]
    [InlineData("12/01/2026", "2026-12-01", "from_day")]
    [InlineData("2026-12-01", "2026-02-30", "to_day")]
    [InlineData("2026-12-01T00:00:00Z", "2026-12-01", "from_day")]
    public void MissingOrOtherFormat_ValidationFailed(string? from, string? to, string field)
    {
        var error = DayRange.Resolve(from, to, 92).Error;

        Assert.Equal(ErrorCodes.ValidationFailed, error.Code);
        Assert.Equal([field], error.Errors!.Keys);
    }

    [Fact]
    public void ToBeforeFrom_InvalidTimeRange() =>
        Assert.Equal(ErrorCodes.InvalidTimeRange, DayRange.Resolve("2026-12-02", "2026-12-01", 92).Error.Code);
}
