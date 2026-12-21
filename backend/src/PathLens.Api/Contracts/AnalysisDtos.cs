using System.Text.Json;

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
    DateTimeOffset StoredAt);
