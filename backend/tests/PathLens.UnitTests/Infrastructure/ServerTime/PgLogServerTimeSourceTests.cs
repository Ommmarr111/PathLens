using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Traces;
using PathLens.Infrastructure.ServerTime;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.UnitTests.Infrastructure.ServerTime;

public sealed class PgLogServerTimeSourceTests : IDisposable
{
    private const string TraceId = "c093c6ec9ce6dcea32906ebf86bf9ffc";
    private const string SpanA = "a73c6432919c36b1";
    private const string SpanB = "b73c6432919c36b2";

    // The span: 17:24:25.860 → 17:24:25.872 (12 ms).
    private static readonly DateTimeOffset SpanStart = new(2026, 12, 4, 17, 24, 25, 860, TimeSpan.Zero);

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("pg-log-");

    public void Dispose() => _folder.Delete(recursive: true);

    /// <summary>A jsonlog line in the shape of the real one in db/demo/README.md.</summary>
    private static string LogLine(string step, double durationMs, string writtenAt, string spanId = SpanA) =>
        "{\"timestamp\":\"" + writtenAt + " UTC\",\"user\":\"checkout\",\"dbname\":\"checkout\",\"pid\":141,"
        + "\"error_severity\":\"LOG\",\"message\":\"duration: " + durationMs.ToString(System.Globalization.CultureInfo.InvariantCulture)
        + " ms  " + step + " <unnamed>: /* pathlens trace_id=" + TraceId + " span_id=" + spanId
        + " */ INSERT INTO orders (product_id, quantity, unit_price)\\nVALUES ($1, $2, $3)\\nRETURNING id, created_at\","
        + "\"detail\":\"Parameters: $1 = '2', $2 = '1', $3 = '19.99'\",\"backend_type\":\"client backend\"}";

    private void WriteLog(params string[] lines) =>
        File.WriteAllLines(Path.Combine(_folder.FullName, "postgresql-17.json"),
            new[] { "{\"timestamp\":\"2026-12-04 17:24:20.000 UTC\",\"error_severity\":\"LOG\",\"message\":\"database system is ready to accept connections\"}" }.Concat(lines));

    private PgLogServerTimeSource Source(string? folder = null) => new(
        MsOptions.Create(new ServerTimeOptions
        {
            Source = ServerTimeOptions.SourcePgLog,
            PgLog = new PgLogOptions { Directory = folder ?? _folder.FullName },
        }),
        NullLogger<PgLogServerTimeSource>.Instance);

    private static ServerTimeRequest Request(string spanId = SpanA) =>
        new(new SpanTiming(TraceId, spanId, SpanStart, SpanStart.AddMilliseconds(12)), "checkout", "database");

    [Fact]
    public async Task ParseBindExecuteInsideTheSpan_IsMeasured_WithTheSumOfTheSteps()
    {
        WriteLog(
            LogLine("parse", 0.05, "2026-12-04 17:24:25.864"),
            LogLine("bind", 0.04, "2026-12-04 17:24:25.865"),
            LogLine("execute", 0.178, "2026-12-04 17:24:25.869"));

        var result = Assert.Single(await Source().GetServerTimesAsync([Request()], CancellationToken.None));

        Assert.Equal(ServerMsStatus.Measured, result.Status);
        Assert.Equal(0.268, result.ServerMs);
    }

    [Fact]
    public async Task EachSpanGetsItsOwnLines()
    {
        WriteLog(
            LogLine("execute", 0.1, "2026-12-04 17:24:25.866", SpanA),
            LogLine("execute", 0.2, "2026-12-04 17:24:25.867", SpanB));

        var results = await Source().GetServerTimesAsync([Request(SpanA), Request(SpanB)], CancellationToken.None);

        Assert.Equal(new double?[] { 0.1, 0.2 }, results.Select(r => r.ServerMs));
    }

    [Fact]
    public async Task NoLineForTheSpan_IsUnmatched()
    {
        WriteLog(LogLine("execute", 0.1, "2026-12-04 17:24:25.866", SpanB));

        var result = Assert.Single(await Source().GetServerTimesAsync([Request(SpanA)], CancellationToken.None));

        Assert.Equal(ServerMsStatus.Unmatched, result.Status);
    }

    [Fact]
    public async Task TwoExecutesForTheSpan_IsAmbiguous()
    {
        WriteLog(
            LogLine("execute", 0.1, "2026-12-04 17:24:25.866"),
            LogLine("execute", 0.1, "2026-12-04 17:24:25.868"));

        var result = Assert.Single(await Source().GetServerTimesAsync([Request()], CancellationToken.None));

        Assert.Equal(ServerMsStatus.Ambiguous, result.Status);
    }

    [Fact]
    public async Task LineWrittenAfterTheSpanEnded_IsOutOfBounds()
    {
        // Written 3 ms after the span ended: beyond the 1 ms timestamp precision (check 3).
        WriteLog(LogLine("execute", 0.1, "2026-12-04 17:24:25.875"));

        var result = Assert.Single(await Source().GetServerTimesAsync([Request()], CancellationToken.None));

        Assert.Equal(ServerMsStatus.OutOfBounds, result.Status);
    }

    [Fact]
    public async Task MissingFolder_IsSourceUnavailable_ForEveryRecord()
    {
        var results = await Source(Path.Combine(_folder.FullName, "missing")).GetServerTimesAsync(
            [Request(SpanA), Request(SpanB)], CancellationToken.None);

        Assert.All(results, r => Assert.Equal(ServerMsStatus.SourceUnavailable, r.Status));
    }

    [Fact]
    public async Task FileLastWrittenBeforeTheSpans_IsNotRead()
    {
        WriteLog(LogLine("execute", 0.1, "2026-12-04 17:24:25.866"));
        File.SetLastWriteTimeUtc(Path.Combine(_folder.FullName, "postgresql-17.json"), SpanStart.UtcDateTime.AddMinutes(-2));

        var result = Assert.Single(await Source().GetServerTimesAsync([Request()], CancellationToken.None));

        Assert.Equal(ServerMsStatus.Unmatched, result.Status);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"timestamp\":\"2026-12-04 17:24:25.869 UTC\",\"message\":\"statement: /* pathlens trace_id=c093c6ec9ce6dcea32906ebf86bf9ffc span_id=a73c6432919c36b1 */ SELECT 1\"}")]
    [InlineData("{\"timestamp\":\"yesterday\",\"message\":\"duration: 0.1 ms  execute <unnamed>: /* pathlens trace_id=c093c6ec9ce6dcea32906ebf86bf9ffc span_id=a73c6432919c36b1 */ SELECT 1\"}")]
    public void TryParse_LineThatIsNotAStepWithATraceComment_IsNull(string raw)
    {
        Assert.Null(PgLogServerTimeSource.TryParse(raw));
    }

    [Fact]
    public void TryParse_RealLine_ReadsAllFields()
    {
        var line = PgLogServerTimeSource.TryParse(LogLine("execute", 0.178, "2026-12-04 17:24:25.869"));

        Assert.Equal(new PgLogLine(TraceId, SpanA, PgLogStep.Execute, 0.178, new DateTimeOffset(2026, 12, 4, 17, 24, 25, 869, TimeSpan.Zero)), line);
    }

    [Fact]
    public void Source_IsPgLog()
    {
        Assert.Equal(ServerMsSource.PgLog, Source().Source);
    }
}
