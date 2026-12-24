using PathLens.Domain.Evidence;

namespace PathLens.Application.Abstractions;

/// <summary>The AI Analysis Service (Phase 2 Baseline §4.6): one bundle in, one checked answer out.</summary>
public interface IAiAnalyzer
{
    Task<AiAnswer> AnalyzeAsync(EvidenceBundle bundle, CancellationToken cancellationToken);
}

/// <summary>
/// The service's answer, with its own checks already done. <see cref="ResultJson"/> is <c>null</c> when the model did not
/// answer with a JSON object; then <see cref="RawOutput"/> holds its text. An invalid result may have any shape, so it
/// stays JSON text here.
/// </summary>
public sealed record AiAnswer(bool Valid, IReadOnlyList<string> Errors, string? ResultJson, string? RawOutput);
