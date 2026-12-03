using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Application.Health;

namespace PathLens.Api.Controllers;

/// <summary><c>GET /api/health</c> (OpenAPI <c>getHealth</c>). <c>/healthz</c> stays the Docker liveness check.</summary>
[ApiController]
[Route("api/health")]
public sealed class HealthController(HealthService healthService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetHealth(CancellationToken cancellationToken) =>
        Ok(HealthDto.Of(await healthService.GetHealthAsync(cancellationToken)));
}
