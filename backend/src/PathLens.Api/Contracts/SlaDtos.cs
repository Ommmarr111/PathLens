using System.Globalization;
using System.Text;
using PathLens.Application.Reports;
using PathLens.Domain.Metrics;
using PathLens.Domain.Reports;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI v1.1 <c>SlaReport</c>.</summary>
public sealed record SlaReportDto(
    string Service, DateOnly FromDay, DateOnly ToDay, double? SlaTargetPct, SlaTotalDto Total, IReadOnlyList<SlaDayDto> Days)
{
    public static SlaReportDto Of(SlaReport r) => new(
        r.Service, r.Range.From, r.Range.To, r.TargetPct, SlaTotalDto.Of(r.Total), r.Days.Select(SlaDayDto.Of).ToList());
}

/// <summary>OpenAPI v1.1 <c>SlaReport.total</c>.</summary>
public sealed record SlaTotalDto(
    double? UptimePct, ValueStatus UptimeStatus, int DaysWithData, int IncidentsOpened, int IncidentsResolved, double? MttrS, bool? Met)
{
    public static SlaTotalDto Of(SlaTotal t) =>
        new(t.UptimePct, t.UptimeStatus, t.DaysWithData, t.IncidentsOpened, t.IncidentsResolved, t.MttrS, t.Met);
}

/// <summary>OpenAPI v1.1 <c>SlaDay</c>.</summary>
public sealed record SlaDayDto(
    DateOnly Day, double? UptimePct, ValueStatus UptimeStatus, long ProbeSamples, int IncidentsOpened, int IncidentsResolved, double? MttrS)
{
    public static SlaDayDto Of(SlaDay d) =>
        new(d.Day, d.UptimePct, d.UptimeStatus, d.ProbeSamples, d.IncidentsOpened, d.IncidentsResolved, d.MttrS);
}

/// <summary>The CSV of <c>exportSlaReport</c>: a header and one line per day; a missing value is an empty field.</summary>
public static class SlaCsv
{
    public static string Write(SlaReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var csv = new StringBuilder("day,service,uptime_pct,uptime_status,probe_samples,incidents_opened,incidents_resolved,mttr_s\r\n");
        foreach (var d in report.Days)
        {
            var status = d.UptimeStatus == ValueStatus.Ok ? "ok" : "no_data";
            csv.Append(
                CultureInfo.InvariantCulture,
                $"{d.Day:yyyy-MM-dd},{report.Service},{d.UptimePct},{status},{d.ProbeSamples},{d.IncidentsOpened},{d.IncidentsResolved},{d.MttrS}\r\n");
        }

        return csv.ToString();
    }
}
