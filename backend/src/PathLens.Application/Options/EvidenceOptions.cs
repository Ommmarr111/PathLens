using System.ComponentModel.DataAnnotations;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Evidence:*</c>: how the evidence builder picks its windows (Phase 2 Baseline §4.4, Addendum §8, D-060). Which nodes and
/// links it looks at comes from the topology (<see cref="Domain.Topology.Monitoring"/>, D-091).
/// </summary>
public sealed class EvidenceOptions
{
    public const string SectionName = "Evidence";

    /// <summary>Length of the baseline window.</summary>
    [Range(1, 86_400)]
    public int BaselineSeconds { get; set; } = 300;

    /// <summary>Quiet gap between the end of the baseline window and the start of the incident window.</summary>
    [Range(0, 86_400)]
    public int BaselineGapSeconds { get; set; } = 30;

    /// <summary>The incident window starts this long before <c>opened_at</c> (the detection window, <c>Detection:WindowSeconds</c>).</summary>
    [Range(0, 86_400)]
    public int IncidentLeadSeconds { get; set; } = 15;

    /// <summary>At most this many traces are read per window; more is noted in <c>data_quality.notes</c>.</summary>
    [Range(1, 10_000)]
    public int MaxTracesPerWindow { get; set; } = 500;
}
