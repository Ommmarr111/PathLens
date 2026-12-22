using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Domain;
using PathLens.Domain.Metrics;

namespace PathLens.Application.Reports;

/// <summary><c>GET /api/uptime</c> and <c>GET /api/mttr</c> (BE-13; Phase 2 Baseline §4.7; OpenAPI v1.1 tag <c>reports</c>).</summary>
public sealed class ServiceReportService(
    ITopologyRepository topology,
    IProbeReader probes,
    IIncidentRepository incidents,
    IOptions<DetectionOptions> detectionOptions,
    IOptions<UptimeOptions> uptimeOptions,
    TimeProvider timeProvider)
{
    public static readonly TimeSpan UptimeDefaultRange = TimeSpan.FromHours(24);
    public static readonly TimeSpan MttrDefaultRange = TimeSpan.FromDays(7);
    public static readonly TimeSpan MttrMaxRange = TimeSpan.FromDays(92);

    /// <summary>The share of successful HTTP uptime probes in the range. A service without a probe has no data.</summary>
    public async Task<Result<UptimeReport>> GetUptimeAsync(
        string? service, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken)
    {
        var request = await ResolveAsync(service, start, end, UptimeDefaultRange, TimeSpan.FromDays(uptimeOptions.Value.MaxRangeDays), cancellationToken);
        if (!request.IsSuccess)
        {
            return request.Error;
        }

        var (name, range) = request.Value;
        var reading = await probes.ReadUptimeAsync(name, range.Start, range.End, cancellationToken);
        return reading.SuccessPct is { } pct
            ? new UptimeReport(name, range, Rounding.Round3(pct), reading.Samples, ValueStatus.Ok)
            : new UptimeReport(name, range, null, 0, ValueStatus.NoData);
    }

    /// <summary>The mean of <c>resolved_at − opened_at</c> over the incidents resolved in the range.</summary>
    public async Task<Result<MttrReport>> GetMttrAsync(
        string? service, DateTimeOffset? start, DateTimeOffset? end, CancellationToken cancellationToken)
    {
        var request = await ResolveAsync(service, start, end, MttrDefaultRange, MttrMaxRange, cancellationToken);
        if (!request.IsSuccess)
        {
            return request.Error;
        }

        var (name, range) = request.Value;
        var resolved = await incidents.ListResolutionTimesAsync(name, range.Start, range.End, cancellationToken);
        var open = await incidents.CountOpenAtAsync(name, range.End, cancellationToken);
        return new MttrReport(
            name,
            range,
            resolved.Count == 0 ? null : Rounding.Round3(resolved.Average(t => t.TotalSeconds)),
            resolved.Count,
            open);
    }

    private async Task<Result<(string Service, QueryRange Range)>> ResolveAsync(
        string? service, DateTimeOffset? start, DateTimeOffset? end, TimeSpan defaultLength, TimeSpan maxLength, CancellationToken cancellationToken)
    {
        var range = QueryRange.Resolve(start, end, timeProvider.GetUtcNow(), defaultLength, maxLength);
        if (!range.IsSuccess)
        {
            return range.Error;
        }

        if (await topology.GetMetaAsync(cancellationToken) is null)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var name = service ?? detectionOptions.Value.Service;
        var nodes = (await topology.GetTopologyAsync(cancellationToken)).Nodes;
        return nodes.Any(n => n.Services.Contains(name, StringComparer.Ordinal))
            ? (name, range.Value)
            : new Error(ErrorCodes.UnknownNode, "Unknown service", $"Service '{name}' is not in the topology.");
    }
}

/// <summary>OpenAPI v1.1 <c>Uptime</c>.</summary>
public sealed record UptimeReport(string Service, QueryRange Range, double? UptimePct, long ProbeSamples, ValueStatus Status);

/// <summary>OpenAPI v1.1 <c>Mttr</c>.</summary>
public sealed record MttrReport(string Service, QueryRange Range, double? MttrS, int IncidentCount, int OpenCount);
