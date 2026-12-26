using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Auth;
using PathLens.Application.Topology;

namespace PathLens.Api.Controllers;

/// <summary><c>/api/topology</c>: the network, its health, and loading another one from a file (admin only, D-091).</summary>
[ApiController]
[Route("api/topology")]
public sealed class TopologyController(
    TopologyQueryService topologyQueryService,
    TopologyHealthService topologyHealthService,
    TopologyImportService topologyImportService) : ControllerBase
{
    /// <summary><c>GET /api/topology/health</c>: map colours (OpenAPI <c>getTopologyHealth</c>).</summary>
    [HttpGet("health")]
    public async Task<IActionResult> GetTopologyHealth(CancellationToken cancellationToken) =>
        (await topologyHealthService.GetHealthAsync(cancellationToken)).ToActionResult(TopologyHealthDto.Of);

    [HttpGet]
    public async Task<IActionResult> GetTopology(CancellationToken cancellationToken) =>
        (await topologyQueryService.GetTopologyAsync(cancellationToken)).ToActionResult(TopologyDto.Of);

    /// <summary><c>POST /api/topology/check</c>: what a topology file would load, or its problems (OpenAPI <c>checkTopology</c>).</summary>
    [HttpPost("check")]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Check(TopologyFileDto file) =>
        topologyImportService.Check(file.Content).ToActionResult(TopologyDto.Of);

    /// <summary><c>POST /api/topology</c>: replace the network by the one of a topology file (OpenAPI <c>importTopology</c>).</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Import(TopologyFileDto file, CancellationToken cancellationToken) =>
        (await topologyImportService.ImportAsync(file.Content, cancellationToken)).ToActionResult(TopologyDto.Of);
}
