using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Sla:*</c> (Phase 2 Baseline §4.7).</summary>
public sealed class SlaOptions
{
    public const string SectionName = "Sla";

    /// <summary>Wanted uptime in percent over the days of a report. <c>null</c> until the team agrees on one.</summary>
    [Range(0, 100, MinimumIsExclusive = true)]
    public double? TargetPct { get; set; }

    /// <summary>Longest report, in days.</summary>
    [Range(1, 366)]
    public int MaxDays { get; set; } = 92;

    /// <summary>False switches the daily job off (tests).</summary>
    public bool DailyEnabled { get; set; } = true;
}
