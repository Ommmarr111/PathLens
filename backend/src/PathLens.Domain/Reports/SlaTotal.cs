using PathLens.Domain.Metrics;

namespace PathLens.Domain.Reports;

/// <summary>The days of a period added up. <see cref="Met"/> is <c>null</c> without a target or without data.</summary>
public sealed record SlaTotal(
    double? UptimePct, int DaysWithData, int IncidentsOpened, int IncidentsResolved, double? MttrS, bool? Met)
{
    public ValueStatus UptimeStatus => UptimePct is null ? ValueStatus.NoData : ValueStatus.Ok;

    /// <summary>
    /// Uptime is weighted by the probes of each day, so a day with one hour of probes counts for one hour. MTTR is weighted
    /// by the resolved incidents, which gives the mean over all of them.
    /// </summary>
    public static SlaTotal Of(IReadOnlyCollection<SlaDay> days, double? targetPct)
    {
        ArgumentNullException.ThrowIfNull(days);

        var probes = days.Where(d => d.UptimePct is not null).Sum(d => d.ProbeSamples);
        double? uptime = probes == 0 ? null : days.Sum(d => (d.UptimePct ?? 0) * d.ProbeSamples) / probes;
        var resolved = days.Sum(d => d.IncidentsResolved);
        double? mttr = resolved == 0 ? null : days.Sum(d => (d.MttrS ?? 0) * d.IncidentsResolved) / resolved;
        return new SlaTotal(
            uptime is { } u ? Rounding.Round3(u) : null,
            days.Count(d => d.UptimePct is not null),
            days.Sum(d => d.IncidentsOpened),
            resolved,
            mttr is { } m ? Rounding.Round3(m) : null,
            uptime is null || targetPct is null ? null : Rounding.Round3(uptime.Value) >= targetPct);
    }
}
