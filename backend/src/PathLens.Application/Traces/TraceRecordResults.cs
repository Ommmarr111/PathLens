using PathLens.Domain.Traces;

namespace PathLens.Application.Traces;

/// <summary>OpenAPI <c>SkippedCounts</c>.</summary>
public sealed record SkippedCounts(int InvalidSpan, int UnresolvedPeer);

/// <summary>OpenAPI <c>TraceRecordList</c>.</summary>
public sealed record TraceRecordList(IReadOnlyList<TraceRecord> Records, SkippedCounts Skipped, bool Truncated);

/// <summary>OpenAPI <c>TraceRecordsForTrace</c>.</summary>
public sealed record TraceRecordsForTrace(string TraceId, IReadOnlyList<TraceRecord> Records, SkippedCounts Skipped);
