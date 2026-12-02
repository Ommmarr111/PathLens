using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>TraceRecords:*</c> query limits (Baseline §4.4, Guidelines §10).</summary>
public sealed class TraceRecordsOptions : IValidatableObject
{
    public const string SectionName = "TraceRecords";

    [Range(1, int.MaxValue)]
    public int DefaultRangeMinutes { get; set; } = 15;

    [Range(1, int.MaxValue)]
    public int MaxRangeMinutes { get; set; } = 60;

    [Range(1, int.MaxValue)]
    public int DefaultLimit { get; set; } = 20;

    [Range(1, int.MaxValue)]
    public int MaxLimit { get; set; } = 100;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DefaultRangeMinutes > MaxRangeMinutes)
        {
            yield return new ValidationResult(
                "DefaultRangeMinutes must not exceed MaxRangeMinutes.",
                [nameof(DefaultRangeMinutes), nameof(MaxRangeMinutes)]);
        }

        if (DefaultLimit > MaxLimit)
        {
            yield return new ValidationResult(
                "DefaultLimit must not exceed MaxLimit.",
                [nameof(DefaultLimit), nameof(MaxLimit)]);
        }
    }
}
