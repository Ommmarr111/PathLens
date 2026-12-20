using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// <see cref="IMetricsReader"/> on Prometheus (Baseline §7.1, Guidelines §9.2). For each metric it runs two
/// instant queries for all targets at once: the value (catalogue <c>promql</c>) and the sample time
/// (<c>timestamp(sample_promql)</c>, D-023). Series that are not targets (for example <c>lo</c>) are ignored.
/// </summary>
public sealed class PrometheusMetricsReader(
    PrometheusClient client, MetricCatalog catalog, IOptions<MetricsOptions> windows) : IMetricsReader
{
    public async Task<MetricReadResult> ReadAsync(
        string canonical, IReadOnlyList<IReadOnlyDictionary<string, string>> targets, CancellationToken cancellationToken)
    {
        var entry = catalog[canonical];
        if (!entry.IsAvailable || targets.Count == 0)
        {
            return new MetricReadResult(entry.IsAvailable, entry.ScrapeIntervalSeconds, targets.Select(_ => new MetricReading(null, null)).ToList());
        }

        var labelValues = targets
            .SelectMany(t => t)
            .GroupBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(pair => pair.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                StringComparer.Ordinal);

        var valuesTask = client.QueryAsync(catalog.BuildQuery(canonical, labelValues, windows.Value), null, cancellationToken);
        var timesTask = client.QueryAsync(catalog.BuildSampleTimeQuery(canonical, labelValues), null, cancellationToken);
        await Task.WhenAll(valuesTask, timesTask);

        var values = await valuesTask;
        var times = await timesTask;
        var readings = targets.Select(target =>
        {
            var value = Find(values, target, entry);
            var time = Find(times, target, entry);
            return new MetricReading(
                value?.Value,
                time is { } t && double.IsFinite(t.Value) ? DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(t.Value * 1000)) : null);
        }).ToList();

        return new MetricReadResult(true, entry.ScrapeIntervalSeconds, readings);
    }

    /// <summary>The series whose labels carry every value of the target (exact match).</summary>
    internal static PrometheusSample? Find(
        IReadOnlyList<PrometheusSample> samples, IReadOnlyDictionary<string, string> target, MetricCatalogEntry entry) =>
        samples.FirstOrDefault(sample => target.All(pair =>
            entry.Labels.TryGetValue(pair.Key, out var label)
            && sample.Labels.TryGetValue(label, out var actual)
            && string.Equals(actual, pair.Value, StringComparison.Ordinal)));
}
