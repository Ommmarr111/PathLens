using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Reports;

namespace PathLens.Api.Controllers;

/// <summary><c>/api/uptime</c> and <c>/api/mttr</c> (OpenAPI v1.1 tag <c>reports</c>, BE-13). Any logged-in user.</summary>
[ApiController]
[Route("api")]
[Authorize]
public sealed class ReportsController(ServiceReportService reports) : ControllerBase
{
    [HttpGet("uptime")]
    public async Task<IActionResult> GetUptime(
        [FromQuery] string? service, [FromQuery] DateTimeOffset? start, [FromQuery] DateTimeOffset? end, CancellationToken cancellationToken) =>
        (await reports.GetUptimeAsync(service, start, end, cancellationToken)).ToActionResult(UptimeDto.Of);

    [HttpGet("mttr")]
    public async Task<IActionResult> GetMttr(
        [FromQuery] string? service, [FromQuery] DateTimeOffset? start, [FromQuery] DateTimeOffset? end, CancellationToken cancellationToken) =>
        (await reports.GetMttrAsync(service, start, end, cancellationToken)).ToActionResult(MttrDto.Of);
}
