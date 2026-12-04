using PathLens.Application.Traces;
using PathLens.Domain.Traces;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI <c>TraceRecord</c>.</summary>
public sealed record TraceRecordDto(
    string TraceId,
    string SpanId,
    DateTimeOffset StartTime,
    string From,
    string To,
    double ClientMs,
    double? ServerMs,
    ServerMsSource ServerMsSource,
    ServerMsStatus ServerMsStatus,
    double? OutsideDbMs)
{
    public static TraceRecordDto Of(TraceRecord r) => new(
        r.TraceId, r.SpanId, r.StartTime, r.From, r.To, r.ClientMs, r.ServerMs, r.ServerMsSource, r.ServerMsStatus, r.OutsideDbMs);
}

/// <summary>OpenAPI <c>SkippedCounts</c>.</summary>
public sealed record SkippedCountsDto(int InvalidSpan, int UnresolvedPeer)
{
    public static SkippedCountsDto Of(SkippedCounts s) => new(s.InvalidSpan, s.UnresolvedPeer);
}

/// <summary>OpenAPI <c>TraceRecordList</c>.</summary>
public sealed record TraceRecordListDto(IReadOnlyList<TraceRecordDto> Records, SkippedCountsDto Skipped, bool Truncated)
{
    public static TraceRecordListDto Of(TraceRecordList list) =>
        new(list.Records.Select(TraceRecordDto.Of).ToList(), SkippedCountsDto.Of(list.Skipped), list.Truncated);
}

/// <summary>OpenAPI <c>TraceRecordsForTrace</c>.</summary>
public sealed record TraceRecordsForTraceDto(string TraceId, IReadOnlyList<TraceRecordDto> Records, SkippedCountsDto Skipped)
{
    public static TraceRecordsForTraceDto Of(TraceRecordsForTrace t) =>
        new(t.TraceId, t.Records.Select(TraceRecordDto.Of).ToList(), SkippedCountsDto.Of(t.Skipped));
}
