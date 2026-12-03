namespace PathLens.Domain.Metrics;

/// <summary>
/// Why a link or node has its map colour (OpenAPI <c>HealthReason</c>).
/// The order here is the order reasons are returned in.
/// </summary>
public enum HealthReason
{
    Loss,
    Utilisation,
    ProbeFailed,
    NoProbeData,
    NoUtilData,
    StaleData,
}
