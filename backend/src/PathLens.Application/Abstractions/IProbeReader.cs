using PathLens.Domain.Incidents;

namespace PathLens.Application.Abstractions;

/// <summary>Reads the HTTP uptime probe of the monitored service (Phase 2 Baseline §4.2). Prometheus failing is an exception.</summary>
public interface IProbeReader
{
    /// <summary>The probes in (<paramref name="start"/>, <paramref name="end"/>], oldest first; empty when there are none.</summary>
    Task<IReadOnlyList<ProbeSample>> ReadAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);
}
