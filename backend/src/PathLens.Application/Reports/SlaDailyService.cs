using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Options;
using PathLens.Domain;
using PathLens.Domain.Reports;

namespace PathLens.Application.Reports;

/// <summary>
/// The daily SLA job (BE-19; Phase 2 Baseline §4.7): stores one row for every UTC day that has ended, for the watched
/// service. It continues after the newest stored day, so a back-end that was off fills the days it missed. A day that
/// Prometheus no longer holds completely has no uptime data; its incidents are still in the platform database.
/// </summary>
public sealed class SlaDailyService(
    IProbeReader probes,
    IIncidentRepository incidents,
    ISlaRepository days,
    ITopologyRepository topology,
    IOptions<UptimeOptions> uptimeOptions,
    IOptions<SlaOptions> slaOptions,
    TimeProvider timeProvider,
    ILogger<SlaDailyService> logger)
{
    /// <summary>How long after midnight a day is complete: the detector writes <c>opened_at</c> and <c>resolved_at</c> about a minute late.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMinutes(5);

    /// <summary>The smallest step of a PostgreSQL time: a day ends one step before the next one starts.</summary>
    private static readonly TimeSpan Step = TimeSpan.FromMicroseconds(1);

    /// <summary>Stores the missing days, oldest first, and returns them. Usually there are none.</summary>
    public async Task<IReadOnlyList<DateOnly>> RunCycleAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if ((await topology.GetMonitoringAsync(cancellationToken))?.Service is not { } service)
        {
            return [];
        }

        var lastEnded = DayOf(now - SettleTime).AddDays(-1);
        var firstInPrometheus = DayOf(now - TimeSpan.FromDays(uptimeOptions.Value.MaxRangeDays)).AddDays(1);

        var newest = await days.FindLastDayAsync(service, cancellationToken);
        var from = newest?.AddDays(1) ?? firstInPrometheus;
        var oldestInAReport = lastEnded.AddDays(1 - slaOptions.Value.MaxDays);
        from = from < oldestInAReport ? oldestInAReport : from;

        var stored = new List<DateOnly>();
        for (var day = from; day <= lastEnded; day = day.AddDays(1))
        {
            var row = await ComputeAsync(service, day, readUptime: day >= firstInPrometheus, cancellationToken);
            if (await days.AddAsync(service, row, now, cancellationToken))
            {
                logger.LogInformation(
                    "SLA day {Day:yyyy-MM-dd} stored for {Service}: uptime {UptimePct} % of {Probes} probes, {Opened} incidents",
                    day, service, row.UptimePct, row.ProbeSamples, row.IncidentsOpened);
                stored.Add(day);
            }
        }

        return stored;
    }

    private async Task<SlaDay> ComputeAsync(string service, DateOnly day, bool readUptime, CancellationToken cancellationToken)
    {
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = start.AddDays(1);
        var uptime = readUptime ? await probes.ReadUptimeAsync(service, start, end, cancellationToken) : new UptimeReading(null, 0);
        var opened = await incidents.CountOpenedAsync(service, start, end - Step, cancellationToken);
        var resolved = await incidents.ListResolutionTimesAsync(service, start, end - Step, cancellationToken);
        return new SlaDay(
            day,
            uptime.SuccessPct is { } pct ? Rounding.Round3(pct) : null,
            uptime.SuccessPct is null ? 0 : uptime.Samples,
            opened,
            resolved.Count,
            resolved.Count == 0 ? null : Rounding.Round3(resolved.Average(t => t.TotalSeconds)));
    }

    private static DateOnly DayOf(DateTimeOffset time) => DateOnly.FromDateTime(time.UtcDateTime);
}
