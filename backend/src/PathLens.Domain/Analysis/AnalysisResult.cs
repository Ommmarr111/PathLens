namespace PathLens.Domain.Analysis;

/// <summary>
/// The analysis result v1.0 (<c>contracts/ai/analysis-result.schema.json</c>): what an analyzer returns for one bundle.
/// The rule engine and the AI service return exactly this shape.
/// </summary>
public sealed record AnalysisResult(
    string SchemaVersion,
    string BundleId,
    AnalyzerInfo Analyzer,
    DateTimeOffset ProducedAt,
    double DurationMs,
    AnalysisStatus Status,
    LayerVerdict Layer,
    IReadOnlyList<Suspect> Suspects,
    string Summary)
{
    public const string CurrentSchemaVersion = "1.0";

    public const int MaxSuspects = 3;
}
