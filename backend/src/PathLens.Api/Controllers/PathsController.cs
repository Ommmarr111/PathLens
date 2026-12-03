using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Paths;

namespace PathLens.Api.Controllers;

/// <summary><c>GET /api/paths?from=&amp;to=</c> (OpenAPI <c>getPath</c>).</summary>
[ApiController]
[Route("api/paths")]
public sealed class PathsController(PathService pathService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPath([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken) =>
        (await pathService.GetPathAsync(from, to, cancellationToken)).ToActionResult(PathDto.Of);
}
