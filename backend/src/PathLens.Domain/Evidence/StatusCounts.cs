namespace PathLens.Domain.Evidence;

/// <summary>Bundle <c>db_calls.status_counts</c>: incident-window records per <c>server_ms_status</c>.</summary>
public sealed record StatusCounts(int Measured, int Estimated, int Unmatched, int Ambiguous, int OutOfBounds, int SourceUnavailable);
