using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Common;
using PathLens.Application.Reports;

namespace PathLens.Api.Controllers;

/// <summary><c>/api/sla/reports</c> and its CSV export (OpenAPI v1.1 tag <c>reports</c>, BE-19). Any logged-in user.</summary>
[ApiController]
[Route("api/sla/reports")]
[Authorize]
public sealed class SlaReportsController(SlaReportService reports) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? service,
        [FromQuery(Name = "from_day")] string? fromDay,
        [FromQuery(Name = "to_day")] string? toDay,
        CancellationToken cancellationToken) =>
        (await reports.GetAsync(service, fromDay, toDay, cancellationToken)).ToActionResult(SlaReportDto.Of);

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] string? service,
        [FromQuery(Name = "from_day")] string? fromDay,
        [FromQuery(Name = "to_day")] string? toDay,
        [FromQuery] string? format,
        CancellationToken cancellationToken)
    {
        if (format is not (null or "csv"))
        {
            return ProblemFactory.ToResult(Error.Validation(new Dictionary<string, string[]> { ["format"] = ["must be csv"] }));
        }

        var report = await reports.GetAsync(service, fromDay, toDay, cancellationToken);
        return report.IsSuccess
            ? File(
                Encoding.UTF8.GetBytes(SlaCsv.Write(report.Value)),
                "text/csv; charset=utf-8",
                $"sla-{report.Value.Service}-{report.Value.Range.From:yyyy-MM-dd}-{report.Value.Range.To:yyyy-MM-dd}.csv")
            : ProblemFactory.ToResult(report.Error);
    }
}
