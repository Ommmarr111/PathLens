using PathLens.Domain.Incidents;

namespace PathLens.Application.Abstractions;

/// <summary>Reads the HTTP uptime probe (Phase 2 Baseline §4.2, §4.7). Prometheus failing is an exception.</summary>
public interface IProbeReader
{
    /// <summary>The probes of <paramref name="service"/> in (<paramref name="start"/>, <paramref name="end"/>], oldest first; empty when there are none.</summary>
    Task<IReadOnlyList<ProbeSample>> ReadAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);

    /// <summary>The share of successful probes of <paramref name="service"/> in the range, computed by Prometheus.</summary>
    Task<UptimeReading> ReadUptimeAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken);
}

/// <summary>Successful probes in percent (<c>null</c> without probes) and the number of probes.</summary>
public sealed record UptimeReading(double? SuccessPct, long Samples);
