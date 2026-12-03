namespace PathLens.Application.Health;

/// <summary>OpenAPI <c>Health.status</c>: <c>degraded</c> if any component is unavailable.</summary>
public enum HealthStatus
{
    Ok,
    Degraded,
}
