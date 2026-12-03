namespace PathLens.Application.Abstractions;

/// <summary>Readiness of the outside sources for <c>/api/health</c> (Guidelines §6.6). Never throws.</summary>
public interface IDependencyChecks
{
    Task<bool> IsPrometheusReadyAsync(CancellationToken cancellationToken);

    Task<bool> IsTempoReadyAsync(CancellationToken cancellationToken);

    /// <summary>The PostgreSQL log folder (<c>ServerTime:PgLog:Directory</c>) exists and can be read.</summary>
    bool IsPgLogReadable();
}
