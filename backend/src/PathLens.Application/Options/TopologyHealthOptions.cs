using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>TopologyHealth:*</c> map-colour thresholds (Baseline §4.3, Guidelines §10).</summary>
public sealed class TopologyHealthOptions : IValidatableObject
{
    public const string SectionName = "TopologyHealth";

    [Range(0.0, 100.0)]
    public double WarningUtilPct { get; set; } = 80;

    [Range(0.0, 100.0)]
    public double CriticalUtilPct { get; set; } = 95;

    [Range(0.0, 100.0)]
    public double CriticalLossPct { get; set; } = 5;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (WarningUtilPct >= CriticalUtilPct)
        {
            yield return new ValidationResult(
                "WarningUtilPct must be lower than CriticalUtilPct.",
                [nameof(WarningUtilPct), nameof(CriticalUtilPct)]);
        }
    }
}
