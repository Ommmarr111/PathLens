using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Traces;

namespace PathLens.Application.Health;

/// <summary>
/// <c>GET /api/health</c> (Guidelines §6.6; OpenAPI <c>getHealth</c>). The platform database is the
/// main source: if it is down, the repository throws and the answer is 503 <c>platform_db_unavailable</c>.
/// Prometheus and Tempo are only reported. The server-time source follows D-022: C (<c>estimated</c>)
/// is available when Prometheus is, because it needs the hop probe latencies; B (<c>pg_log</c>) when its
/// log folder can be read.
/// </summary>
public sealed class HealthService(
    ITopologyRepository repository,
    IDependencyChecks checks,
    IOptions<ServerTimeOptions> serverTime,
    TimeProvider timeProvider)
{
    public async Task<HealthReport> GetHealthAsync(CancellationToken cancellationToken)
    {
        var meta = await repository.GetMetaAsync(cancellationToken);

        var prometheusTask = checks.IsPrometheusReadyAsync(cancellationToken);
        var tempoTask = checks.IsTempoReadyAsync(cancellationToken);
        await Task.WhenAll(prometheusTask, tempoTask);

        var prometheus = Status(await prometheusTask);
        var tempo = Status(await tempoTask);
        var (active, sourceStatus) = serverTime.Value.Source == ServerTimeOptions.SourcePgLog
            ? (ServerMsSource.PgLog, Status(checks.IsPgLogReadable()))
            : (ServerMsSource.Estimated, prometheus);

        var degraded = prometheus == ComponentStatus.Unavailable
            || tempo == ComponentStatus.Unavailable
            || sourceStatus == ComponentStatus.Unavailable;

        return new HealthReport(
            degraded ? HealthStatus.Degraded : HealthStatus.Ok,
            timeProvider.GetUtcNow(),
            ComponentStatus.Ok,
            prometheus,
            tempo,
            active,
            sourceStatus,
            meta);
    }

    private static ComponentStatus Status(bool available) => available ? ComponentStatus.Ok : ComponentStatus.Unavailable;
}
