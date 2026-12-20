using PathLens.Domain.Traces;

namespace PathLens.Application.Traces;

/// <summary>OpenAPI <c>SkippedCounts</c>.</summary>
public sealed record SkippedCounts(int InvalidSpan, int UnresolvedPeer);

/// <summary>OpenAPI <c>TraceRecordList</c>.</summary>
public sealed record TraceRecordList(IReadOnlyList<TraceRecord> Records, SkippedCounts Skipped, bool Truncated);

/// <summary>OpenAPI <c>TraceRecordsForTrace</c>.</summary>
public sealed record TraceRecordsForTrace(string TraceId, IReadOnlyList<TraceRecord> Records, SkippedCounts Skipped);

/// <summary>A trace record with its span's ERROR flag (bundle <c>Stats.error_count</c>).</summary>
public sealed record ObservedTraceRecord(TraceRecord Record, bool IsError);

/// <summary>The trace records of one evidence window. <see cref="Truncated"/>: the trace limit was reached.</summary>
public sealed record TraceRecordWindow(IReadOnlyList<ObservedTraceRecord> Records, SkippedCounts Skipped, bool Truncated);
