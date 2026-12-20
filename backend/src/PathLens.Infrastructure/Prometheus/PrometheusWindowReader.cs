using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// <see cref="IWindowMetricsReader"/> on Prometheus (Phase 2 Baseline §4.4). For each metric it runs three instant queries
/// at the window end for all targets at once: <c>avg_over_time</c>, <c>max_over_time</c> and <c>count_over_time</c> of the
/// catalogue query as a subquery over the window, one point per scrape interval. The present share is the count divided by
/// the number of points in the window.
/// </summary>
public sealed class PrometheusWindowReader(
    PrometheusClient client, MetricCatalog catalog, IOptions<MetricsOptions> windows) : IWindowMetricsReader
{
    public async Task<WindowReadResult> ReadWindowAsync(
        string canonical,
        IReadOnlyList<IReadOnlyDictionary<string, string>> targets,
        DateTimeOffset start,
        DateTimeOffset end,
        CancellationToken cancellationToken)
    {
        var entry = catalog[canonical];
        if (!entry.IsAvailable || targets.Count == 0)
        {
            return new WindowReadResult(entry.IsAvailable, targets.Select(_ => WindowReading.None).ToList());
        }

        if (end <= start)
        {
            throw new ArgumentException("The window must end after it starts.", nameof(end));
        }

        var labelValues = targets
            .SelectMany(t => t)
            .GroupBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(pair => pair.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                StringComparer.Ordinal);

        var rangeSeconds = Math.Max(1, (int)Math.Round((end - start).TotalSeconds));
        Task<IReadOnlyList<PrometheusSample>> Query(string function) => client.QueryAsync(
            catalog.BuildWindowQuery(function, canonical, labelValues, windows.Value, rangeSeconds), end, cancellationToken);

        var meanTask = Query("avg_over_time");
        var maxTask = Query("max_over_time");
        var countTask = Query("count_over_time");
        await Task.WhenAll(meanTask, maxTask, countTask);

        var (means, maxes, counts) = (await meanTask, await maxTask, await countTask);
        var points = (double)rangeSeconds / entry.ScrapeIntervalSeconds;
        var readings = targets.Select(target =>
        {
            var count = PrometheusMetricsReader.Find(counts, target, entry)?.Value;
            var share = count is double c && double.IsFinite(c) && c > 0 ? Math.Min(1, c / points) : 0;
            return new WindowReading(
                PrometheusMetricsReader.Find(means, target, entry)?.Value,
                PrometheusMetricsReader.Find(maxes, target, entry)?.Value,
                share);
        }).ToList();

        return new WindowReadResult(true, readings);
    }
}
