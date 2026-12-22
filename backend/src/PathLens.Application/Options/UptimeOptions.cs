using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary><c>Uptime:*</c> (Phase 2 Baseline §4.7).</summary>
public sealed class UptimeOptions
{
    public const string SectionName = "Uptime";

    /// <summary>Longest range of <c>GET /api/uptime</c>: what Prometheus keeps.</summary>
    [Range(1, 366)]
    public int MaxRangeDays { get; set; } = 7;
}
