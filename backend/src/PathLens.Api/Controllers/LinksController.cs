using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Links;

namespace PathLens.Api.Controllers;

/// <summary><c>GET /api/links/metrics?link_ids=L2,L3</c> (OpenAPI <c>getLinkMetrics</c>; form style, not exploded).</summary>
[ApiController]
[Route("api/links")]
public sealed class LinksController(LinkMetricsService linkMetricsService) : ControllerBase
{
    [HttpGet("metrics")]
    public async Task<IActionResult> GetLinkMetrics([FromQuery(Name = "link_ids")] string? linkIds, CancellationToken cancellationToken)
    {
        var ids = linkIds?.Split(',', StringSplitOptions.TrimEntries);
        return (await linkMetricsService.GetLinkMetricsAsync(ids, cancellationToken)).ToActionResult(LinkMetricsSnapshotDto.Of);
    }
}
