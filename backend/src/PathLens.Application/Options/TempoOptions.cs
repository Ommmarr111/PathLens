using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Tempo:*</c> (Guidelines §9.3, §10).
/// <c>Tempo:Attributes:*</c> is added with the Tempo reader, once <c>span-attributes.md</c> exists.
/// </summary>
public sealed class TempoOptions
{
    public const string SectionName = "Tempo";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int TimeoutSeconds { get; set; } = 10;

    [Required]
    public string ServiceName { get; set; } = "checkout";
}
