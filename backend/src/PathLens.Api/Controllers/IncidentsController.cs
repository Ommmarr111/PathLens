using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Incidents;

namespace PathLens.Api.Controllers;

/// <summary><c>/api/incidents</c> (OpenAPI v1.1 tag <c>incidents</c>, BE-12). Read-only; any logged-in user.</summary>
[ApiController]
[Route("api/incidents")]
[Authorize]
public sealed class IncidentsController(IncidentQueryService incidents) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] DateTimeOffset? start,
        [FromQuery] DateTimeOffset? end,
        [FromQuery] int? limit,
        CancellationToken cancellationToken) =>
        (await incidents.ListAsync(status, start, end, limit, cancellationToken)).ToActionResult(IncidentListDto.Of);

    [HttpGet("{incident_id}")]
    public async Task<IActionResult> Get([FromRoute(Name = "incident_id")] string incidentId, CancellationToken cancellationToken) =>
        (await incidents.GetAsync(incidentId, cancellationToken)).ToActionResult(IncidentDetailDto.Of);

    [HttpGet("{incident_id}/evidence")]
    public async Task<IActionResult> GetEvidence([FromRoute(Name = "incident_id")] string incidentId, CancellationToken cancellationToken) =>
        (await incidents.GetEvidenceAsync(incidentId, cancellationToken)).ToActionResult(body => JsonElement.Parse(body));

    [HttpGet("{incident_id}/analyses")]
    public async Task<IActionResult> ListAnalyses([FromRoute(Name = "incident_id")] string incidentId, CancellationToken cancellationToken) =>
        (await incidents.ListAnalysesAsync(incidentId, cancellationToken)).ToActionResult(AnalysisListDto.Of);
}
