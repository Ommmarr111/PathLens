using PathLens.Application.Reports;
using PathLens.Domain.Metrics;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI v1.1 <c>Uptime</c>.</summary>
public sealed record UptimeDto(string Service, DateTimeOffset Start, DateTimeOffset End, double? UptimePct, long ProbeSamples, ValueStatus Status)
{
    public static UptimeDto Of(UptimeReport r) => new(r.Service, r.Range.Start, r.Range.End, r.UptimePct, r.ProbeSamples, r.Status);
}

/// <summary>OpenAPI v1.1 <c>Mttr</c>.</summary>
public sealed record MttrDto(string Service, DateTimeOffset Start, DateTimeOffset End, double? MttrS, int IncidentCount, int OpenCount)
{
    public static MttrDto Of(MttrReport r) => new(r.Service, r.Range.Start, r.Range.End, r.MttrS, r.IncidentCount, r.OpenCount);
}
