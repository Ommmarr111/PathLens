using PathLens.Domain.Analysis;

namespace PathLens.Application.Abstractions;

/// <summary>Stores analyzer answers in <c>analysis</c> (Phase 2 Baseline §4.1, §4.3: every answer is kept).</summary>
public interface IAnalysisRepository
{
    /// <summary>Stores a valid result for the incident's bundle and returns the stored row.</summary>
    Task<StoredAnalysis> AddValidAsync(string incidentId, AnalysisResult result, CancellationToken cancellationToken);

    /// <summary>Stores an answer of the AI Analysis Service, valid or not, and returns the stored row.</summary>
    Task<StoredAnalysis> AddAiAsync(string incidentId, string bundleId, AiAnswer answer, CancellationToken cancellationToken);

    /// <summary>The incidents whose bundle was built at or after <paramref name="builtSince"/> and that have no AI answer, oldest bundle first.</summary>
    Task<IReadOnlyList<string>> ListWithoutAiAsync(DateTimeOffset builtSince, CancellationToken cancellationToken);

    /// <summary>Every stored answer for the incident, oldest first (<c>rules</c> and <c>ai</c>).</summary>
    Task<IReadOnlyList<StoredAnalysis>> ListAsync(string incidentId, CancellationToken cancellationToken);
}

/// <summary>
/// One stored row (OpenAPI v1.1 <c>Analysis</c>). <see cref="ResultJson"/> is the stored JSON of the result, or
/// <c>null</c> when an AI answer could not be parsed (then <see cref="RawOutput"/> holds its text).
/// </summary>
public sealed record StoredAnalysis(
    string AnalysisId,
    string IncidentId,
    string BundleId,
    AnalyzerKind AnalyzerKind,
    bool Valid,
    IReadOnlyList<string> Errors,
    string? ResultJson,
    string? RawOutput,
    DateTimeOffset StoredAt);
