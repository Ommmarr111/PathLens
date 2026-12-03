using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Topology;

namespace PathLens.Api.Controllers;

/// <summary><c>GET /api/topology</c> (OpenAPI <c>getTopology</c>).</summary>
[ApiController]
[Route("api/topology")]
public sealed class TopologyController(TopologyQueryService topologyQueryService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetTopology(CancellationToken cancellationToken) =>
        (await topologyQueryService.GetTopologyAsync(cancellationToken)).ToActionResult(TopologyDto.Of);
}
