using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Prometheus:*</c> (Guidelines §9.2, §10).</summary>
public sealed class PrometheusOptions
{
    public const string SectionName = "Prometheus";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int TimeoutSeconds { get; set; } = 5;
}
