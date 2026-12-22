using PathLens.Domain.Reports;

namespace PathLens.Application.Abstractions;

/// <summary>Reads and writes <c>sla_daily</c> (Phase 2 Baseline §4.1; Guidelines Phase 2 Addendum §4).</summary>
public interface ISlaRepository
{
    /// <summary>The newest stored day of the service, or <c>null</c>.</summary>
    Task<DateOnly?> FindLastDayAsync(string service, CancellationToken cancellationToken);

    /// <summary>Stores a day. False when the service already has that day.</summary>
    Task<bool> AddAsync(string service, SlaDay day, DateTimeOffset computedAt, CancellationToken cancellationToken);

    /// <summary>The stored days of the service in [from, to], oldest first.</summary>
    Task<IReadOnlyList<SlaDay>> ListAsync(string service, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
