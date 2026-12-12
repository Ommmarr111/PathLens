using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Errors;
using PathLens.Application.Common;

namespace PathLens.Api.Controllers;

/// <summary>
/// The Phase 2 placeholders of the OpenAPI contract (<c>x-phase2</c>: listIncidents, getUptime, getMttr,
/// listSlaReports, runAnalysis). Not implemented in Phase 1: each answers 501 with the contract's
/// <c>NotImplementedPhase2</c> problem (<c>code</c> <c>internal_error</c>), instead of 404 (D-040).
/// </summary>
[ApiController]
[Route("api")]
public sealed class Phase2PlaceholdersController : ControllerBase
{
    public const string Title = "Not implemented in Phase 1";

    [HttpGet("incidents")]
    public IActionResult ListIncidents() => NotImplementedInPhase1("Incidents");

    [HttpGet("uptime")]
    public IActionResult GetUptime() => NotImplementedInPhase1("Uptime");

    [HttpGet("mttr")]
    public IActionResult GetMttr() => NotImplementedInPhase1("MTTR");

    [HttpGet("sla/reports")]
    public IActionResult ListSlaReports() => NotImplementedInPhase1("SLA reports");

    [HttpPost("analysis")]
    public IActionResult RunAnalysis() => NotImplementedInPhase1("AI analysis");

    private static ObjectResult NotImplementedInPhase1(string feature) =>
        new(ProblemFactory.Create(
            StatusCodes.Status501NotImplemented,
            ErrorCodes.InternalError,
            Title,
            $"{feature} come in Phase 2."))
        {
            StatusCode = StatusCodes.Status501NotImplemented,
            ContentTypes = { ProblemFactory.ContentType },
        };
}
