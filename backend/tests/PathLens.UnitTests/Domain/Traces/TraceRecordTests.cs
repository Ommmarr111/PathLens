using PathLens.Domain.Traces;

namespace PathLens.UnitTests.Domain.Traces;

public class TraceRecordTests
{
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    private const string SpanId = "00f067aa0ba902b7";

    private static readonly DateTimeOffset T0 = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    private static SpanTiming SpanOfTicks(long ticks) => new(TraceId, SpanId, T0, T0.AddTicks(ticks));

    // 12.3456 ms (1 tick = 100 ns).
    private static readonly SpanTiming Span = SpanOfTicks(123_456);

    [Fact]
    public void Create_Measured_SetsOutsideDbMs()
    {
        var serverTime = TimingValidator.Validate(
            Span,
            [new ServerTimeEntry(TraceId, SpanId, T0.AddMilliseconds(1), T0.AddMilliseconds(9), 8.0)],
            TimeSpan.FromMilliseconds(1));

        var record = TraceRecord.Create(Span, "checkout", "database", ServerMsSource.PgLog, serverTime);

        Assert.Equal(12.346, record.ClientMs);
        Assert.Equal(8.0, record.ServerMs);
        Assert.Equal(ServerMsStatus.Measured, record.ServerMsStatus);
        Assert.Equal(4.346, record.OutsideDbMs);
        Assert.Equal(T0, record.StartTime);
        Assert.Equal(TraceId, record.TraceId);
        Assert.Equal(SpanId, record.SpanId);
    }

    [Fact]
    public void Create_Estimated_OutsideDbMsIsNull()
    {
        // Edge case 16: with C, outside_db_ms is always null.
        var record = TraceRecord.Create(
            Span, "checkout", "database", ServerMsSource.Estimated, ServerTimeResult.FromEstimate(10.5));

        Assert.Equal(10.5, record.ServerMs);
        Assert.Equal(ServerMsStatus.Estimated, record.ServerMsStatus);
        Assert.Null(record.OutsideDbMs);
    }

    [Theory]
    [InlineData(ServerMsSource.PgLog)]
    [InlineData(ServerMsSource.Estimated)]
    public void Create_SourceUnavailable_ServerMsAndOutsideAreNull(ServerMsSource source)
    {
        var record = TraceRecord.Create(Span, "checkout", "database", source, ServerTimeResult.SourceUnavailable);

        Assert.Null(record.ServerMs);
        Assert.Null(record.OutsideDbMs);
        Assert.Equal(ServerMsStatus.SourceUnavailable, record.ServerMsStatus);
    }

    [Fact]
    public void Create_EstimatedResultWithPgLogSource_Throws()
    {
        Assert.Throws<ArgumentException>(() => TraceRecord.Create(
            Span, "checkout", "database", ServerMsSource.PgLog, ServerTimeResult.FromEstimate(5)));
    }

    [Fact]
    public void Create_UnmatchedWithEstimatedSource_Throws()
    {
        Assert.Throws<ArgumentException>(() => TraceRecord.Create(
            Span, "checkout", "database", ServerMsSource.Estimated, ServerTimeResult.Unmatched));
    }

    [Theory]
    [InlineData(0)]        // end = start
    [InlineData(-10)]      // end before start
    [InlineData(4)]        // 0.0004 ms rounds to 0.000
    public void Create_InvalidSpan_Throws(long ticks)
    {
        var span = SpanOfTicks(ticks);

        Assert.False(span.IsValid);
        Assert.Throws<ArgumentException>(() => TraceRecord.Create(
            span, "checkout", "database", ServerMsSource.Estimated, ServerTimeResult.SourceUnavailable));
    }

    [Fact]
    public void SpanTiming_SmallestValidDuration_IsValid()
    {
        var span = SpanOfTicks(5); // 0.0005 ms rounds to 0.001

        Assert.True(span.IsValid);
        Assert.Equal(0.001, span.ClientMs);
    }

    [Fact]
    public void Create_EmptyPeer_Throws()
    {
        Assert.Throws<ArgumentException>(() => TraceRecord.Create(
            Span, "checkout", " ", ServerMsSource.Estimated, ServerTimeResult.SourceUnavailable));
    }
}
