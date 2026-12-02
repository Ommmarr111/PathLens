using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>LinkRange:*</c> limits for the link metrics range endpoint (Baseline §4.4, Guidelines §10).</summary>
public sealed class LinkRangeOptions
{
    public const string SectionName = "LinkRange";

    [Range(1, int.MaxValue)]
    public int MaxRangeMinutes { get; set; } = 60;

    [Range(1, int.MaxValue)]
    public int DefaultStepSeconds { get; set; } = 5;
}
