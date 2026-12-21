using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PathLens.Api.Contracts;
using PathLens.Api.Errors;
using PathLens.Application.Analysis;
using PathLens.Application.Auth;

namespace PathLens.Api.Controllers;

/// <summary><c>POST /api/analysis</c>: run an analyzer on an incident's stored bundle (OpenAPI v1.1 <c>runAnalysis</c>). Admin only.</summary>
[ApiController]
[Route("api/analysis")]
[Authorize(Roles = Roles.Admin)]
public sealed class AnalysisController(AnalysisService analysisService) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Run(AnalysisRequestDto request, CancellationToken cancellationToken) =>
        (await analysisService.RunAsync(request.IncidentId, request.Analyzer, cancellationToken))
            .ToActionResult(stored => new AnalysisDto(
                stored.AnalysisId,
                stored.IncidentId,
                stored.BundleId,
                stored.AnalyzerKind.ToString().ToLowerInvariant(),
                stored.Valid,
                stored.Errors,
                stored.ResultJson is null ? null : JsonDocument.Parse(stored.ResultJson).RootElement.Clone(),
                stored.RawOutput,
                stored.StoredAt));
}
