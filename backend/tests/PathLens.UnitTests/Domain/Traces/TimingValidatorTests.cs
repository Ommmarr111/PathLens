using PathLens.Domain.Traces;

namespace PathLens.UnitTests.Domain.Traces;

public class TimingValidatorTests
{
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string SpanId = "00f067aa0ba902b7";

    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    // A 10 ms span: T0 → T0 + 10 ms.
    private static readonly SpanTiming Span = new(TraceId, SpanId, T0, T0.AddMilliseconds(10));

    private static readonly TimeSpan Precision = TimeSpan.FromMilliseconds(1);

    private static ServerTimeEntry Entry(double startMs, double endMs, double durationMs, string spanId = SpanId)
        => new(TraceId, spanId, T0.AddMilliseconds(startMs), T0.AddMilliseconds(endMs), durationMs);

    [Fact]
    public void Validate_AllChecksPass_ReturnsMeasured()
    {
        var result = TimingValidator.Validate(Span, [Entry(2, 6, 4.0004)], Precision);

        Assert.Equal(ServerMsStatus.Measured, result.Status);
        Assert.Equal(4.0, result.ServerMs);
    }

    [Fact]
    public void Validate_NoEntryForSpan_ReturnsUnmatched()
    {
        // Check 1: an entry of another span does not count.
        var result = TimingValidator.Validate(Span, [Entry(2, 6, 4, spanId: "1111111111111111")], Precision);

        Assert.Equal(ServerMsStatus.Unmatched, result.Status);
        Assert.Null(result.ServerMs);
    }

    [Fact]
    public void Validate_NoEntries_ReturnsUnmatched()
    {
        Assert.Equal(ServerMsStatus.Unmatched, TimingValidator.Validate(Span, [], Precision).Status);
    }

    [Fact]
    public void Validate_TwoStatementsForSpan_ReturnsAmbiguous()
    {
        // Check 2.
        var result = TimingValidator.Validate(Span, [Entry(1, 3, 2), Entry(4, 6, 2)], Precision);

        Assert.Equal(ServerMsStatus.Ambiguous, result.Status);
        Assert.Null(result.ServerMs);
    }

    [Fact]
    public void Validate_EntryThatIsNotOneStatement_ReturnsAmbiguous()
    {
        // Check 2: one entry, but its log lines were not exactly one statement (D-027).
        var entry = Entry(2, 6, 4) with { IsOneStatement = false };

        Assert.Equal(ServerMsStatus.Ambiguous, TimingValidator.Validate(Span, [entry], Precision).Status);
    }

    [Theory]
    [InlineData(-1.5, 4, 2)]   // starts before the span, beyond the precision
    [InlineData(5, 11.5, 2)]   // ends after the span, beyond the precision
    [InlineData(6, 4, 2)]      // ends before it starts
    public void Validate_ServerTimeOutsideSpan_ReturnsOutOfBounds(double startMs, double endMs, double durationMs)
    {
        // Check 3.
        var result = TimingValidator.Validate(Span, [Entry(startMs, endMs, durationMs)], Precision);

        Assert.Equal(ServerMsStatus.OutOfBounds, result.Status);
        Assert.Null(result.ServerMs);
    }

    [Fact]
    public void Validate_ServerTimeWithinPrecision_ReturnsMeasured()
    {
        // Check 3 allows only the log timestamp precision as tolerance.
        var result = TimingValidator.Validate(Span, [Entry(-1, 10.9, 9)], Precision);

        Assert.Equal(ServerMsStatus.Measured, result.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.0004)]          // rounds to 0.000
    [InlineData(10.001)]          // more than client_ms (10.000)
    [InlineData(-2)]
    [InlineData(double.NaN)]
    public void Validate_ServerMsSizeWrong_ReturnsOutOfBounds(double durationMs)
    {
        // Check 4: 0 < server_ms ≤ client_ms.
        var result = TimingValidator.Validate(Span, [Entry(0, 10, durationMs)], Precision);

        Assert.Equal(ServerMsStatus.OutOfBounds, result.Status);
    }

    [Fact]
    public void Validate_ServerMsEqualsClientMs_ReturnsMeasured()
    {
        var result = TimingValidator.Validate(Span, [Entry(0, 10, 10)], Precision);

        Assert.Equal(ServerMsStatus.Measured, result.Status);
        Assert.Equal(10.0, result.ServerMs);
    }

    [Fact]
    public void Validate_InvalidSpan_Throws()
    {
        var invalid = new SpanTiming(TraceId, SpanId, T0, T0);

        Assert.Throws<ArgumentException>(() => TimingValidator.Validate(invalid, [], Precision));
    }

    [Fact]
    public void FromEstimate_Value_ReturnsEstimated()
    {
        var result = ServerTimeResult.FromEstimate(3.21449);

        Assert.Equal(ServerMsStatus.Estimated, result.Status);
        Assert.Equal(3.214, result.ServerMs);
    }

    [Fact]
    public void FromEstimate_NoValue_ReturnsSourceUnavailable()
    {
        Assert.Equal(ServerMsStatus.SourceUnavailable, ServerTimeResult.FromEstimate(null).Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.5)]
    [InlineData(0.0004)]
    [InlineData(double.NaN)]
    public void FromEstimate_NotPositive_ReturnsOutOfBounds(double estimate)
    {
        var result = ServerTimeResult.FromEstimate(estimate);

        Assert.Equal(ServerMsStatus.OutOfBounds, result.Status);
        Assert.Null(result.ServerMs);
    }
}
