using System.Globalization;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain.Incidents;

namespace PathLens.Infrastructure.Prometheus;

/// <summary>
/// <see cref="IProbeReader"/> on Prometheus: one instant query with a range selector returns the stored samples of the
/// three blackbox series (<c>probe_success</c>, <c>probe_http_status_code</c>, <c>probe_duration_seconds</c>) of job
/// <c>Detection:UptimeJob</c>. The samples of one scrape share a timestamp, which joins them into one probe.
/// </summary>
public sealed class PrometheusProbeReader(PrometheusClient client, IOptions<DetectionOptions> detection) : IProbeReader
{
    private const string Success = "probe_success";
    private const string Status = "probe_http_status_code";
    private const string Duration = "probe_duration_seconds";

    public async Task<IReadOnlyList<ProbeSample>> ReadAsync(DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var options = detection.Value;
        var seconds = Math.Max(1, (int)Math.Ceiling((end - start).TotalSeconds));
        var query = string.Create(
            CultureInfo.InvariantCulture,
            $"{{__name__=~\"{Success}|{Status}|{Duration}\",dst=\"{MetricCatalog.EscapeString(options.Service)}\",job=\"{MetricCatalog.EscapeString(options.UptimeJob)}\"}}[{seconds}s]");
        var series = await client.QuerySamplesAsync(query, end, cancellationToken);

        Dictionary<DateTimeOffset, double> Points(string name) => series
            .Where(s => s.Labels.GetValueOrDefault("__name__") == name)
            .SelectMany(s => s.Points)
            .GroupBy(p => p.Timestamp)
            .ToDictionary(g => g.Key, g => g.First().Value);

        var (success, status, duration) = (Points(Success), Points(Status), Points(Duration));
        return success
            .Where(p => p.Key > start && p.Key <= end && status.ContainsKey(p.Key) && duration.ContainsKey(p.Key))
            .OrderBy(p => p.Key)
            .Select(p => new ProbeSample(p.Key, p.Value == 1, (int)status[p.Key], duration[p.Key] * 1000))
            .ToList();
    }

    public async Task<UptimeReading> ReadUptimeAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var seconds = Math.Max(1, (int)Math.Round((end - start).TotalSeconds));
        var selector = string.Create(
            CultureInfo.InvariantCulture,
            $"{Success}{{dst=\"{MetricCatalog.EscapeString(service)}\",job=\"{MetricCatalog.EscapeString(detection.Value.UptimeJob)}\"}}[{seconds}s]");
        var share = await client.QueryAsync($"avg_over_time({selector})", end, cancellationToken);
        var count = await client.QueryAsync($"count_over_time({selector})", end, cancellationToken);
        return share.Count == 0 || count.Count == 0
            ? new UptimeReading(null, 0)
            : new UptimeReading(share[0].Value * 100, (long)count[0].Value);
    }
}
