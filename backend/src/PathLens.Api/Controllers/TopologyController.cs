using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Topology;

namespace PathLens.Api.Controllers;

/// <summary><c>GET /api/topology</c> and <c>/api/topology/health</c>.</summary>
[ApiController]
[Route("api/topology")]
public sealed class TopologyController(
    TopologyQueryService topologyQueryService, TopologyHealthService topologyHealthService) : ControllerBase
{
    /// <summary><c>GET /api/topology/health</c>: map colours (OpenAPI <c>getTopologyHealth</c>).</summary>
    [HttpGet("health")]
    public async Task<IActionResult> GetTopologyHealth(CancellationToken cancellationToken) =>
        (await topologyHealthService.GetHealthAsync(cancellationToken)).ToActionResult(TopologyHealthDto.Of);

    [HttpGet]
    public async Task<IActionResult> GetTopology(CancellationToken cancellationToken) =>
        (await topologyQueryService.GetTopologyAsync(cancellationToken)).ToActionResult(TopologyDto.Of);
}
