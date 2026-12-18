using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Analysis
{
    public string AnalysisId { get; set; } = null!;

    public string IncidentId { get; set; } = null!;

    public string BundleId { get; set; } = null!;

    public string AnalyzerKind { get; set; } = null!;

    public string? AnalyzerName { get; set; }

    public string? AnalyzerVersion { get; set; }

    public string? Model { get; set; }

    public bool Valid { get; set; }

    public string Errors { get; set; } = null!;

    public string? RawOutput { get; set; }

    public string? Status { get; set; }

    public string? Layer { get; set; }

    public double? DurationMs { get; set; }

    public DateTime? ProducedAt { get; set; }

    public DateTime StoredAt { get; set; }

    public string? Body { get; set; }

    public virtual EvidenceBundle Bundle { get; set; } = null!;

    public virtual Incident Incident { get; set; } = null!;
}
