using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Traces;

namespace PathLens.Api.Controllers;

/// <summary><c>/api/trace-records</c> (OpenAPI <c>listTraceRecords</c>, <c>getTraceRecords</c>).</summary>
[ApiController]
[Route("api/trace-records")]
public sealed class TraceRecordsController(TraceRecordService traceRecordService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] DateTimeOffset? start, [FromQuery] DateTimeOffset? end, [FromQuery] int? limit, CancellationToken cancellationToken) =>
        (await traceRecordService.ListAsync(start, end, limit, cancellationToken)).ToActionResult(TraceRecordListDto.Of);

    [HttpGet("{trace_id}")]
    public async Task<IActionResult> GetForTrace([FromRoute(Name = "trace_id")] string traceId, CancellationToken cancellationToken) =>
        (await traceRecordService.GetForTraceAsync(traceId, cancellationToken)).ToActionResult(TraceRecordsForTraceDto.Of);
}
