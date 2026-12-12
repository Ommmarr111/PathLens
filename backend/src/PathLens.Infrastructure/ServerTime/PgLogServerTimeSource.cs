using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Traces;

namespace PathLens.Infrastructure.ServerTime;

/// <summary>
/// B (Baseline §4.2, §7.3; Guidelines §9.4; T-17b, enabled by D-036): <c>server_ms</c> from the demo
/// database's JSON log, read from <c>ServerTime:PgLog:Directory</c> (a read-only mount). checkout puts
/// <c>/* pathlens trace_id=… span_id=… */</c> in front of every statement (V13), so each log line names
/// its span. The lines of a span become one entry (<see cref="PgLogStatement"/>) and go through the four
/// timing checks (<see cref="TimingValidator"/>).
/// <list type="bullet">
/// <item>Only files written since the earliest span started are read; a line is parsed only when its
/// span is one of the requested ones.</item>
/// <item>The log is a secondary source: an unreadable folder or file gives <c>source_unavailable</c>
/// for every record, and the request still succeeds (Guidelines §6.5).</item>
/// </list>
/// The back-end never connects to the demo database (Baseline §4.2).
/// </summary>
public sealed partial class PgLogServerTimeSource(
    IOptions<ServerTimeOptions> options,
    ILogger<PgLogServerTimeSource> logger) : IServerTimeSource
{
    /// <summary>jsonlog timestamps have millisecond precision (V19): the only tolerance of check 3.</summary>
    public static readonly TimeSpan LogTimestampPrecision = TimeSpan.FromMilliseconds(1);

    private const string SpanIdMarker = "span_id=";

    public ServerMsSource Source => ServerMsSource.PgLog;

    public async Task<IReadOnlyList<ServerTimeResult>> GetServerTimesAsync(
        IReadOnlyList<ServerTimeRequest> requests, CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
        {
            return Array.Empty<ServerTimeResult>();
        }

        Dictionary<(string TraceId, string SpanId), List<PgLogLine>> lines;
        try
        {
            var since = requests.Min(r => r.Span.Start);
            var wanted = requests.Select(r => r.Span.SpanId).ToHashSet(StringComparer.Ordinal);
            lines = await ReadLinesAsync(since, wanted, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "The PostgreSQL log cannot be read: records get source_unavailable");
            return requests.Select(_ => ServerTimeResult.SourceUnavailable).ToList();
        }

        return requests
            .Select(r => lines.TryGetValue((r.Span.TraceId, r.Span.SpanId), out var found)
                ? TimingValidator.Validate(r.Span, [PgLogStatement.Combine(found)], LogTimestampPrecision)
                : ServerTimeResult.Unmatched)
            .ToList();
    }

    private async Task<Dictionary<(string, string), List<PgLogLine>>> ReadLinesAsync(
        DateTimeOffset since, HashSet<string> wantedSpanIds, CancellationToken cancellationToken)
    {
        var directory = options.Value.PgLog.Directory;
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"PgLog:Directory '{directory}' does not exist.");
        }

        // A file last written before the earliest span started cannot hold its lines. One minute of
        // margin covers a clock step between the file's mtime and the log timestamps (one host, V19).
        var files = new DirectoryInfo(directory).EnumerateFiles("*.json")
            .Where(f => f.LastWriteTimeUtc >= since.UtcDateTime.AddMinutes(-1))
            .OrderBy(f => f.LastWriteTimeUtc)
            .ToList();

        var found = new Dictionary<(string, string), List<PgLogLine>>();
        foreach (var file in files)
        {
            // PostgreSQL keeps writing the current file, and the cleanup may delete an old one.
            await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 1 << 16, useAsync: true);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(cancellationToken) is { } raw)
            {
                if (!IsWanted(raw, wantedSpanIds) || TryParse(raw) is not { } line)
                {
                    continue;
                }

                var key = (line.TraceId, line.SpanId);
                if (!found.TryGetValue(key, out var list))
                {
                    found[key] = list = [];
                }

                list.Add(line);
            }
        }

        return found;
    }

    /// <summary>Cheap test before any JSON parsing: does the line name one of the requested spans?</summary>
    private static bool IsWanted(string raw, HashSet<string> wantedSpanIds)
    {
        var at = raw.IndexOf(SpanIdMarker, StringComparison.Ordinal);
        return at >= 0
               && raw.Length >= at + SpanIdMarker.Length + 16
               && wantedSpanIds.Contains(raw.Substring(at + SpanIdMarker.Length, 16));
    }

    /// <summary>
    /// One jsonlog line, for example <c>{"timestamp":"2026-12-04 17:24:25.869 UTC", …,
    /// "message":"duration: 0.031 ms  execute &lt;unnamed&gt;: /* pathlens trace_id=… span_id=… */ SELECT …"}</c>.
    /// Lines that are not a step duration with a trace comment give null.
    /// </summary>
    public static PgLogLine? TryParse(string raw)
    {
        string? timestamp;
        string? message;
        try
        {
            using var json = JsonDocument.Parse(raw);
            var root = json.RootElement;
            timestamp = root.TryGetProperty("timestamp", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            message = root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }

        if (timestamp is null || message is null)
        {
            return null;
        }

        var step = StepPattern().Match(message);
        var comment = CommentPattern().Match(message);
        if (!step.Success || !comment.Success
            || !double.TryParse(step.Groups[1].ValueSpan, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var durationMs)
            || !DateTimeOffset.TryParseExact(timestamp, "yyyy-MM-dd HH:mm:ss.fff 'UTC'", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at))
        {
            return null;
        }

        var kind = step.Groups[2].Value switch
        {
            "parse" => PgLogStep.Parse,
            "bind" => PgLogStep.Bind,
            _ => PgLogStep.Execute,
        };
        return new PgLogLine(comment.Groups[1].Value, comment.Groups[2].Value, kind, durationMs, at);
    }

    // log_min_duration_statement = 0 writes "duration: <ms> ms  <step> <statement name>: <query>" (BE-3 S2 log).
    [GeneratedRegex(@"^duration: ([0-9]+(?:\.[0-9]+)?) ms  (parse|bind|execute) [^:]*: ", RegexOptions.CultureInvariant)]
    private static partial Regex StepPattern();

    // The comment checkout's EF Core interceptor puts in front of every statement (V13).
    [GeneratedRegex(@"/\* pathlens trace_id=([0-9a-f]{32}) span_id=([0-9a-f]{16}) \*/", RegexOptions.CultureInvariant)]
    private static partial Regex CommentPattern();
}
