namespace PathLens.Domain.Analysis;

/// <summary>Result <c>analyzer</c>. <see cref="Model"/> is <c>null</c> for the rule engine.</summary>
public sealed record AnalyzerInfo(AnalyzerKind Kind, string Name, string Version, string? Model);
