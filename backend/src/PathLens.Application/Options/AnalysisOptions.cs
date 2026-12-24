using System.ComponentModel.DataAnnotations;
using PathLens.Application.Analysis;

namespace PathLens.Application.Options;

/// <summary><c>Analysis:*</c>: what happens after an incident opens (Phase 2 Baseline §4.3).</summary>
public sealed class AnalysisOptions : IValidatableObject
{
    public const string SectionName = "Analysis";

    /// <summary>The evidence bundle is built this long after the incident opened, or when it resolves if that is earlier.</summary>
    [Range(0, 3600)]
    public int DelaySeconds { get; set; } = 60;

    /// <summary>
    /// Analyzers that run on every new bundle, comma separated. <c>ai</c> runs in a loop of its own (D-082) and needs
    /// <c>AiService:BaseUrl</c>; Compose sets both.
    /// </summary>
    public string AutoAnalyzers { get; set; } = AnalysisService.Rules;

    public IReadOnlyList<string> AutoAnalyzerNames =>
        (AutoAnalyzers ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var unknown = AutoAnalyzerNames.Where(a => a is not (AnalysisService.Rules or AnalysisService.Ai)).ToList();
        if (unknown.Count > 0)
        {
            yield return new ValidationResult(
                $"AutoAnalyzers may hold rules and ai, not {string.Join(", ", unknown)}.", [nameof(AutoAnalyzers)]);
        }
    }
}
