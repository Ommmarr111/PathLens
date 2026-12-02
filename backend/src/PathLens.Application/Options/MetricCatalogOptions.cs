using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>MetricCatalog:Path</c> (Guidelines §9.2, §10).</summary>
public sealed class MetricCatalogOptions
{
    public const string SectionName = "MetricCatalog";

    [Required]
    public string Path { get; set; } = "config/metric-catalog.json";
}
