using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Domain.Reports;

namespace PathLens.Application.Reports;

/// <summary><c>GET /api/sla/reports</c> and its export (BE-19; Phase 2 Baseline §4.7): the stored days and their total.</summary>
public sealed class SlaReportService(ReportedService services, ISlaRepository days, IOptions<SlaOptions> options)
{
    public async Task<Result<SlaReport>> GetAsync(string? service, string? fromDay, string? toDay, CancellationToken cancellationToken)
    {
        var range = DayRange.Resolve(fromDay, toDay, options.Value.MaxDays);
        if (!range.IsSuccess)
        {
            return range.Error;
        }

        var name = await services.ResolveAsync(service, cancellationToken);
        if (!name.IsSuccess)
        {
            return name.Error;
        }

        var stored = await days.ListAsync(name.Value, range.Value.From, range.Value.To, cancellationToken);
        var target = options.Value.TargetPct;
        return new SlaReport(name.Value, range.Value, target, SlaTotal.Of(stored, target), stored);
    }
}

/// <summary>OpenAPI v1.1 <c>SlaReport</c>.</summary>
public sealed record SlaReport(string Service, DayRange Range, double? TargetPct, SlaTotal Total, IReadOnlyList<SlaDay> Days);
