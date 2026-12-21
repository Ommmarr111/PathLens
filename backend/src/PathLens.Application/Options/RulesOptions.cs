using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Rules:Path</c>: the rule engine's thresholds and weights (Phase 2 Baseline §4.5, D-061).</summary>
public sealed class RulesOptions
{
    public const string SectionName = "Rules";

    [Required]
    public string Path { get; set; } = "config/rules.json";
}
