using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Infrastructure.Prometheus;
using PathLens.Infrastructure.Tempo;

namespace PathLens.Infrastructure.Health;

/// <summary>
/// <see cref="IDependencyChecks"/>: Prometheus <c>/-/ready</c>, Tempo <c>/ready</c> (both checked on
/// real instances in CI) and the PostgreSQL log folder. Each check uses its upstream's own timeout.
/// </summary>
public sealed class DependencyChecks(
    PrometheusClient prometheus,
    TempoClient tempo,
    IOptions<PrometheusOptions> prometheusOptions,
    IOptions<TempoOptions> tempoOptions,
    IOptions<ServerTimeOptions> serverTime) : IDependencyChecks
{
    public Task<bool> IsPrometheusReadyAsync(CancellationToken cancellationToken) =>
        prometheus.IsReadyAsync(TimeSpan.FromSeconds(prometheusOptions.Value.TimeoutSeconds), cancellationToken);

    public Task<bool> IsTempoReadyAsync(CancellationToken cancellationToken) =>
        tempo.IsReadyAsync(TimeSpan.FromSeconds(tempoOptions.Value.TimeoutSeconds), cancellationToken);

    public bool IsPgLogReadable()
    {
        var directory = serverTime.Value.PgLog.Directory;
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return false;
        }

        try
        {
            _ = Directory.EnumerateFiles(directory).FirstOrDefault();
            return true;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
