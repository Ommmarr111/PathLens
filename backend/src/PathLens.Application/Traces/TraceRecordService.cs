using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Domain.Topology;
using PathLens.Domain.Traces;

namespace PathLens.Application.Traces;

/// <summary>
/// <c>GET /api/trace-records</c> and <c>/api/trace-records/{trace_id}</c> (Baseline §4.2, §7.2; Guidelines §7):
/// read the spans of the watched service, keep its DB CLIENT spans, skip invalid spans, resolve the peer through the alias table,
/// get <c>server_ms</c>, run the timing rules, count what was skipped. Limit and order: D-024.
/// </summary>
public sealed partial class TraceRecordService(
    ITraceReader traceReader,
    ITopologyRepository repository,
    IServerTimeSource serverTimeSource,
    IOptions<TempoOptions> tempoOptions,
    IOptions<TraceRecordsOptions> recordOptions,
    TimeProvider timeProvider)
{
    public async Task<Result<TraceRecordList>> ListAsync(
        DateTimeOffset? start, DateTimeOffset? end, int? limit, CancellationToken cancellationToken)
    {
        var options = recordOptions.Value;
        if (start.HasValue != end.HasValue)
        {
            return InvalidRange("Give both start and end, or neither.");
        }

        var to = end ?? timeProvider.GetUtcNow();
        var from = start ?? to.AddMinutes(-options.DefaultRangeMinutes);
        if (to <= from)
        {
            return InvalidRange("end must be after start.");
        }

        if (to - from > TimeSpan.FromMinutes(options.MaxRangeMinutes))
        {
            return InvalidRange($"The range can be at most {options.MaxRangeMinutes} minutes.");
        }

        var max = limit ?? options.DefaultLimit;
        if (max < 1 || max > options.MaxLimit)
        {
            return Error.Validation(new Dictionary<string, string[]> { ["limit"] = [$"must be between 1 and {options.MaxLimit}"] });
        }

        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        if (await repository.GetMonitoringAsync(cancellationToken) is not { } watched)
        {
            return new TraceRecordList([], new SkippedCounts(0, 0), false);
        }

        // One trace has at least one DB call, so limit + 1 traces tell whether there is more (D-024).
        var spans = await traceReader.GetSpansAsync(watched.Service, from, to, max + 1, cancellationToken);
        var traceCount = spans.Select(s => s.TraceId).Distinct(StringComparer.Ordinal).Count();
        var inRange = spans.Where(s => s.StartNs >= ToUnixNs(from) && s.StartNs <= ToUnixNs(to)).ToList();

        var (built, skipped) = await BuildAsync(watched, inRange, cancellationToken);
        var records = built.Select(b => b.Record).ToList();

        // Keep the newest `limit` records, returned oldest first.
        var newest = records.OrderByDescending(r => r.StartTime).ThenBy(r => r.SpanId, StringComparer.Ordinal).Take(max).ToList();
        var truncated = records.Count > max || traceCount > max;
        return new TraceRecordList(newest.OrderBy(r => r.StartTime).ThenBy(r => r.SpanId, StringComparer.Ordinal).ToList(), skipped, truncated);
    }

    public async Task<Result<TraceRecordsForTrace>> GetForTraceAsync(string? traceId, CancellationToken cancellationToken)
    {
        if (traceId is null || !TraceIdPattern().IsMatch(traceId))
        {
            return Error.Validation(new Dictionary<string, string[]> { ["trace_id"] = ["must be 32 lowercase hex digits"] });
        }

        if (await repository.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var trace = await traceReader.GetTraceAsync(traceId, cancellationToken);
        if (!trace.IsSuccess)
        {
            return trace.Error;
        }

        if (await repository.GetMonitoringAsync(cancellationToken) is not { } watched)
        {
            return new TraceRecordsForTrace(traceId, [], new SkippedCounts(0, 0));
        }

        var (built, skipped) = await BuildAsync(watched, trace.Value, cancellationToken);
        var records = built.Select(b => b.Record).ToList();
        return new TraceRecordsForTrace(traceId, records.OrderBy(r => r.StartTime).ThenBy(r => r.SpanId, StringComparer.Ordinal).ToList(), skipped);
    }

    /// <summary>
    /// Every trace record of <paramref name="watched"/> that starts in [<paramref name="start"/>, <paramref name="end"/>], with its span's ERROR flag,
    /// from at most <paramref name="traceLimit"/> traces (the evidence builder, Phase 2 Baseline §4.4). No range or limit
    /// checks: the caller owns the window. <c>Truncated</c> is true when the limit was reached.
    /// </summary>
    public async Task<TraceRecordWindow> ReadWindowAsync(
        Monitoring watched, DateTimeOffset start, DateTimeOffset end, int traceLimit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(traceLimit, 1);
        var spans = await traceReader.GetSpansAsync(watched.Service, start, end, traceLimit, cancellationToken);
        var traceCount = spans.Select(s => s.TraceId).Distinct(StringComparer.Ordinal).Count();
        var inRange = spans.Where(s => s.StartNs >= ToUnixNs(start) && s.StartNs <= ToUnixNs(end)).ToList();
        var (records, skipped) = await BuildAsync(watched, inRange, cancellationToken);
        return new TraceRecordWindow(
            records.OrderBy(r => r.Record.StartTime).ThenBy(r => r.Record.SpanId, StringComparer.Ordinal).ToList(),
            skipped,
            traceCount >= traceLimit);
    }

    private async Task<(List<ObservedTraceRecord> Records, SkippedCounts Skipped)> BuildAsync(
        Monitoring watched, IReadOnlyList<SpanModel> spans, CancellationToken cancellationToken)
    {
        var tempo = tempoOptions.Value;
        var dbSpans = spans
            .Where(s => s.Kind == SpanKind.Client
                        && s.ServiceName == watched.Service
                        && s.Attributes.ContainsKey(tempo.Attributes.DbSystem))
            .ToList();

        // from: the node that runs the traced service; to: the peer through the alias table (Baseline §4.1).
        var peers = dbSpans.Select(s => s.Attributes.GetValueOrDefault(tempo.Attributes.PeerAddress))
            .OfType<string>()
            .ToList();
        var nodes = await repository.ResolveAliasesAsync(peers, cancellationToken);

        var invalid = 0;
        var unresolved = 0;
        var requests = new List<ServerTimeRequest>();
        var errors = new List<bool>();
        foreach (var span in dbSpans)
        {
            var timing = new SpanTiming(span.TraceId, span.SpanId, FromUnixNs(span.StartNs), FromUnixNs(span.EndNs));
            if (!timing.IsValid)
            {
                invalid++;
                continue;
            }

            var peer = span.Attributes.GetValueOrDefault(tempo.Attributes.PeerAddress);
            if (peer is null || !nodes.TryGetValue(peer, out var toNode))
            {
                unresolved++;
                continue;
            }

            requests.Add(new ServerTimeRequest(timing, watched.ServiceNode, toNode));
            errors.Add(span.IsError);
        }

        var serverTimes = requests.Count == 0 ? [] : await serverTimeSource.GetServerTimesAsync(requests, cancellationToken);
        var records = requests
            .Select((r, i) => new ObservedTraceRecord(
                TraceRecord.Create(r.Span, r.FromNode, r.ToNode, serverTimeSource.Source, serverTimes[i]), errors[i]))
            .ToList();

        return (records, new SkippedCounts(invalid, unresolved));
    }

    private static Error InvalidRange(string detail) => new(ErrorCodes.InvalidTimeRange, "Invalid time range", detail);

    private static long ToUnixNs(DateTimeOffset time) => (time - DateTimeOffset.UnixEpoch).Ticks * 100;

    private static DateTimeOffset FromUnixNs(long ns) => DateTimeOffset.UnixEpoch.AddTicks(ns / 100);

    [GeneratedRegex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex TraceIdPattern();
}
