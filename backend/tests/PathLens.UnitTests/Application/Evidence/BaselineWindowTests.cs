using PathLens.Application.Evidence;
using PathLens.Domain.Evidence;

namespace PathLens.UnitTests.Application.Evidence;

/// <summary>Where the baseline goes when earlier incidents are close (D-093). Times are seconds; the usual window is 300 to 600.</summary>
public class BaselineWindowTests
{
    private static readonly DateTimeOffset Zero = new(2026, 12, 26, 14, 0, 0, TimeSpan.Zero);

    private static TimeWindow Window(int start, int end) => new(Zero.AddSeconds(start), Zero.AddSeconds(end));

    private static TimeWindow? Choose(int earliest, params (int Start, int End)[] busy) =>
        BaselineWindow.Choose(Window(300, 600), busy.Select(b => Window(b.Start, b.End)), TimeSpan.FromSeconds(30), Zero.AddSeconds(earliest));

    [Fact]
    public void NoEarlierIncident_TheUsualWindow() => Assert.Equal(Window(300, 600), Choose(0));

    [Theory]
    [InlineData(100, 300)]      // ends as the window starts
    [InlineData(600, 700)]      // starts as the window ends
    public void AnIncidentBesideTheWindow_TheUsualWindow(int start, int end) => Assert.Equal(Window(300, 600), Choose(0, (start, end)));

    [Fact]
    public void AnIncidentAtTheStart_OnlyTheTimeAfterIt() => Assert.Equal(Window(450, 600), Choose(0, (200, 450)));

    [Fact]
    public void AnIncidentJustBefore_MovesBackBeforeIt() => Assert.Equal(Window(100, 400), Choose(0, (400, 580)));

    [Fact]
    public void ThirtyFreeSecondsAreEnough() => Assert.Equal(Window(570, 600), Choose(0, (400, 570)));

    [Fact]
    public void SeveralIncidents_InAnyOrder_TheNewestFreeTime() =>
        Assert.Equal(Window(250, 380), Choose(-500, (100, 250), (500, 590), (380, 505)));

    [Fact]
    public void OneInsideAnother_CountsOnce() => Assert.Equal(Window(-100, 200), Choose(-500, (200, 590), (300, 400)));

    [Fact]
    public void NotFurtherBackThanAllowed() => Assert.Equal(Window(200, 400), Choose(200, (400, 590)));

    [Theory]
    [InlineData(300)]
    [InlineData(280)]
    public void NoFreeTime_Null(int earliest) => Assert.Null(Choose(earliest, (300, 590)));
}
