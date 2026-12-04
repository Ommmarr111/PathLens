using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Tempo:*</c> (Guidelines §9.3, §10).
/// <c>Tempo:Attributes:*</c> is added with the Tempo reader, once <c>span-attributes.md</c> exists.
/// </summary>
public sealed class TempoOptions : IValidatableObject
{
    public const string SectionName = "Tempo";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int TimeoutSeconds { get; set; } = 10;

    [Required]
    public string ServiceName { get; set; } = "checkout";

    /// <summary>
    /// <c>Tempo:Attributes:*</c>: span attribute names from <c>/contracts/span-attributes.md</c>. No defaults in
    /// code (Guidelines §10): the values are in appsettings.json, and the app does not start without them.
    /// </summary>
    public TempoAttributesOptions Attributes { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Attributes.DbSystem))
        {
            yield return new ValidationResult("Attributes:DbSystem is required (see /contracts/span-attributes.md).", ["Attributes:DbSystem"]);
        }

        if (string.IsNullOrWhiteSpace(Attributes.PeerAddress))
        {
            yield return new ValidationResult("Attributes:PeerAddress is required (see /contracts/span-attributes.md).", ["Attributes:PeerAddress"]);
        }
    }
}
