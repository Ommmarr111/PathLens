using PathLens.Domain.Traces;

namespace PathLens.UnitTests.Domain.Traces;

public class PgLogStatementTests
{
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string SpanId = "00f067aa0ba902b7";

    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    private static PgLogLine Line(PgLogStep step, double durationMs, double writtenAtMs, string spanId = SpanId)
        => new(TraceId, spanId, step, durationMs, T0.AddMilliseconds(writtenAtMs));

    [Fact]
    public void Combine_ParseBindExecute_SumsDurationsAndSpansAllLines()
    {
        // As in the BE-3 log: three lines per statement, each written when its step ends.
        var entry = PgLogStatement.Combine(
        [
            Line(PgLogStep.Parse, 0.05, 2),
            Line(PgLogStep.Bind, 0.04, 3),
            Line(PgLogStep.Execute, 0.08, 4),
        ]);

        Assert.True(entry.IsOneStatement);
        Assert.Equal(0.17, entry.DurationMs, 9);
        Assert.Equal(T0.AddMilliseconds(2 - 0.05), entry.Start);
        Assert.Equal(T0.AddMilliseconds(4), entry.End);
        Assert.Equal((TraceId, SpanId), (entry.TraceId, entry.SpanId));
    }

    [Fact]
    public void Combine_ExecuteOnly_IsOneStatement()
    {
        Assert.True(PgLogStatement.Combine([Line(PgLogStep.Execute, 0.1, 5)]).IsOneStatement);
    }

    [Theory]
    [InlineData(PgLogStep.Execute, PgLogStep.Execute)]   // two statements
    [InlineData(PgLogStep.Parse, PgLogStep.Parse)]       // two parses and one execute
    [InlineData(PgLogStep.Parse, PgLogStep.Bind)]        // no execute (with the extra line below)
    public void Combine_NotExactlyOneStatement_IsNotOneStatement(PgLogStep a, PgLogStep b)
    {
        var third = a == PgLogStep.Parse && b == PgLogStep.Bind ? PgLogStep.Bind : PgLogStep.Execute;

        Assert.False(PgLogStatement.Combine([Line(a, 0.1, 1), Line(b, 0.1, 2), Line(third, 0.1, 3)]).IsOneStatement);
    }

    [Fact]
    public void Combine_NoLines_Throws()
    {
        Assert.Throws<ArgumentException>(() => PgLogStatement.Combine([]));
    }

    [Fact]
    public void Combine_LinesOfTwoSpans_Throws()
    {
        Assert.Throws<ArgumentException>(() => PgLogStatement.Combine(
            [Line(PgLogStep.Execute, 0.1, 1), Line(PgLogStep.Execute, 0.1, 2, spanId: "1111111111111111")]));
    }
}
