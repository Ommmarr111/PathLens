using Microsoft.Extensions.Logging.Abstractions;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Domain.Traces;
using PathLens.Infrastructure.Tempo;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace PathLens.IntegrationTests.Tempo;

/// <summary>
/// The Tempo reader against a real Tempo (T-10 "back-end prints a trace record"). Runs only in the CI
/// job "Trace flow", after checkout has sent spans, with <c>TEMPO_URL</c> set. The other test runs
/// leave it out with <c>--filter "Category!=LiveTempo"</c>; it is never skipped, and fails without
/// <c>TEMPO_URL</c>.
/// </summary>
[Trait("Category", "LiveTempo")]
public class LiveTempoTests(ITestOutputHelper output)
{
    private static TempoTraceReader Reader()
    {
        var url = Environment.GetEnvironmentVariable("TEMPO_URL")
            ?? throw new InvalidOperationException("TEMPO_URL is not set: this test needs a running Tempo.");
        var options = new TempoOptions { BaseUrl = url, ServiceName = "checkout" };
        var http = new HttpClient
        {
            BaseAddress = new Uri(url.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
        };
        return new TempoTraceReader(new TempoClient(http, NullLogger<TempoClient>.Instance), MsOptions.Create(options));
    }

    private static List<SpanModel> DbClientSpans(IEnumerable<SpanModel> spans) => spans
        .Where(s => s.Kind == SpanKind.Client && s.Attributes.GetValueOrDefault("db.system.name") == "postgresql")
        .ToList();

    [Fact]
    public async Task GetSpansAsync_RecentCheckoutTraces_PrintsTraceRecords()
    {
        var end = DateTimeOffset.UtcNow;
        var spans = await Reader().GetSpansAsync(end.AddMinutes(-15), end, 20, TestContext.Current.CancellationToken);
        var dbSpans = DbClientSpans(spans);

        Assert.NotEmpty(dbSpans);
        foreach (var span in dbSpans)
        {
            Assert.Matches("^[0-9a-f]{32}$", span.TraceId);
            Assert.Matches("^[0-9a-f]{16}$", span.SpanId);
            Assert.Equal("checkout", span.ServiceName);

            // The record as it will look with C before the probe data exists. The peer is the raw
            // server.address here; T-11 resolves it through the alias table.
            var timing = new SpanTiming(span.TraceId, span.SpanId, FromUnixNs(span.StartNs), FromUnixNs(span.EndNs));
            var record = TraceRecord.Create(
                timing, "checkout", span.Attributes["server.address"], ServerMsSource.Estimated, ServerTimeResult.SourceUnavailable);

            output.WriteLine(
                $"trace_id={record.TraceId} span_id={record.SpanId} start={record.StartTime:O} from={record.From} " +
                $"to={record.To} client_ms={record.ClientMs} server_ms_status={record.ServerMsStatus}");
        }
    }

    [Fact]
    public async Task GetTraceAsync_FoundTrace_ReturnsItsSpans()
    {
        var end = DateTimeOffset.UtcNow;
        var reader = Reader();
        var any = (await reader.GetSpansAsync(end.AddMinutes(-15), end, 1, TestContext.Current.CancellationToken)).First();

        var result = await reader.GetTraceAsync(any.TraceId, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.All(result.Value, s => Assert.Equal(any.TraceId, s.TraceId));
    }

    [Fact]
    public async Task GetTraceAsync_RandomId_ReturnsUnknownTrace()
    {
        var randomId = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));

        var result = await Reader().GetTraceAsync(randomId, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.UnknownTrace, result.Error.Code);
    }

    private static DateTimeOffset FromUnixNs(long ns) => DateTimeOffset.UnixEpoch.AddTicks(ns / 100);
}
