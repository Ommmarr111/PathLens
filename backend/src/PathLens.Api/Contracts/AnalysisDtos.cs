using System.Text.Json;
using PathLens.Application.Abstractions;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI v1.1 <c>AnalysisRequest</c>. Validated in Application, so both fields may arrive empty.</summary>
public sealed record AnalysisRequestDto(string? IncidentId, string? Analyzer);

/// <summary>OpenAPI v1.1 <c>Analysis</c>: <see cref="Result"/> is the stored result JSON as it is.</summary>
public sealed record AnalysisDto(
    string AnalysisId,
    string IncidentId,
    string BundleId,
    string AnalyzerKind,
    bool Valid,
    IReadOnlyList<string> Errors,
    JsonElement? Result,
    string? RawOutput,
    DateTimeOffset StoredAt)
{
    public static AnalysisDto Of(StoredAnalysis stored) => new(
        stored.AnalysisId,
        stored.IncidentId,
        stored.BundleId,
        stored.AnalyzerKind.ToString().ToLowerInvariant(),
        stored.Valid,
        stored.Errors,
        stored.ResultJson is null ? null : JsonElement.Parse(stored.ResultJson),
        stored.RawOutput,
        stored.StoredAt);
}
