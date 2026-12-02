namespace PathLens.Domain.Metrics;

/// <summary>
/// Status of one metric value. Matches the OpenAPI <c>ValueStatus</c> enum
/// (ok, no_data, stale, upstream_error, not_available) and Baseline §4.3.
/// </summary>
public enum ValueStatus
{
    Ok,
    NoData,
    Stale,
    UpstreamError,
    NotAvailable,
}
