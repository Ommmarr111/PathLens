using System.ComponentModel.DataAnnotations;
using PathLens.Domain.Incidents;

namespace PathLens.Application.Options;

/// <summary><c>Detection:*</c>: the static detector (Phase 2 Baseline §4.2; values from the calibration run, D-070).</summary>
public sealed class DetectionOptions
{
    public const string SectionName = "Detection";

    /// <summary>False switches the detector and the automatic analysis off (tests).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The monitored service, as named in the topology and in the probe's <c>dst</c> label.</summary>
    [Required]
    public string Service { get; set; } = "checkout";

    /// <summary>Prometheus job of the HTTP uptime probe.</summary>
    [Required]
    public string UptimeJob { get; set; } = "uptime_checkout";

    /// <summary>Time between two evaluations.</summary>
    [Range(1, 3600)]
    public int IntervalSeconds { get; set; } = 5;

    /// <summary>Length of the evaluated window; at one probe a second it must hold <see cref="SymptomEvaluator.MinProbes"/> probes.</summary>
    [Range(SymptomEvaluator.MinProbes, 3600)]
    public int WindowSeconds { get; set; } = 15;

    /// <summary>Evaluations in a row with a symptom before an incident opens.</summary>
    [Range(1, 100)]
    public int OpenAfter { get; set; } = 2;

    /// <summary>Time without a symptom before the incident resolves.</summary>
    [Range(1, 3600)]
    public int HoldSeconds { get; set; } = 60;

    /// <summary><c>slow</c>: mean duration of the answered probes in the window, from this value up.</summary>
    [Range(0.001, 60_000)]
    public double SlowMs { get; set; } = 15;

    /// <summary><c>errors</c>: share of failed probes in the window, from this value up.</summary>
    [Range(0.001, 100)]
    public double ErrorsPct { get; set; } = 10;

    public DetectionRules Rules => new(
        TimeSpan.FromSeconds(IntervalSeconds),
        TimeSpan.FromSeconds(WindowSeconds),
        OpenAfter,
        TimeSpan.FromSeconds(HoldSeconds),
        SlowMs,
        ErrorsPct);
}
