using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>AiService:*</c>: the AI Analysis Service (Phase 2 Baseline §4.6).</summary>
public sealed class AiServiceOptions : IValidatableObject
{
    public const string SectionName = "AiService";

    /// <summary>Empty: there is no AI service. Required when <c>ai</c> is in <c>Analysis:AutoAnalyzers</c>.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Longer than the service waits for the model (<c>AI_MODEL_TIMEOUT_S</c>, 55), so its answer arrives.</summary>
    [Range(1, 600)]
    public int TimeoutSeconds { get; set; } = 60;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BaseUrl);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsConfigured && !(Uri.TryCreate(BaseUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https"))
        {
            yield return new ValidationResult("BaseUrl must be an http or https address.", [nameof(BaseUrl)]);
        }
    }
}
