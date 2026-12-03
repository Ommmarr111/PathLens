namespace PathLens.Infrastructure.Prometheus;

/// <summary>One metric of <c>config/metric-catalog.json</c> (Guidelines §9.2, D-020).</summary>
public sealed record MetricCatalogEntry(
    string Canonical,
    string? PromQl,
    string? SamplePromQl,
    MetricWindow Window,
    int ScrapeIntervalSeconds,
    IReadOnlyDictionary<string, string> Matchers,
    IReadOnlyDictionary<string, string> Labels)
{
    /// <summary>The metric name is not confirmed yet: report <c>not_available</c>, never guess.</summary>
    public bool IsAvailable => PromQl is not null;
}
