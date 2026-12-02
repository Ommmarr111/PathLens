using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Metrics:*</c> (Guidelines §9.2, §10; windows from Metrics.md R2).</summary>
public sealed class MetricsOptions
{
    public const string SectionName = "Metrics";

    [Range(1, int.MaxValue)]
    public int RateWindowSeconds { get; set; } = 5;

    [Range(1, int.MaxValue)]
    public int LossWindowSeconds { get; set; } = 30;

    /// <summary>A sample is stale when it is older than <c>StaleFactor × scrape_interval_s</c>.</summary>
    [Range(1.0, double.MaxValue)]
    public double StaleFactor { get; set; } = 5;
}
