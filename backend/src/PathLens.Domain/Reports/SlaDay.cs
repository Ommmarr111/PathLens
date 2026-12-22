using PathLens.Domain.Metrics;

namespace PathLens.Domain.Reports;

/// <summary>
/// One UTC day of a service (<c>sla_daily</c>; Phase 2 Baseline §4.1, §4.7). <see cref="UptimePct"/> is <c>null</c> for a day
/// without probes, never 0; <see cref="MttrS"/> is the mean over the incidents resolved that day.
/// </summary>
public sealed record SlaDay(
    DateOnly Day, double? UptimePct, long ProbeSamples, int IncidentsOpened, int IncidentsResolved, double? MttrS)
{
    public ValueStatus UptimeStatus => UptimePct is null ? ValueStatus.NoData : ValueStatus.Ok;
}
