using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Incident
{
    public string IncidentId { get; set; } = null!;

    public string AffectedService { get; set; } = null!;

    public string SymptomKind { get; set; } = null!;

    public string SymptomDescription { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime OpenedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public string Detector { get; set; } = null!;

    public string DetectorVersion { get; set; } = null!;

    public virtual Service AffectedServiceNavigation { get; set; } = null!;

    public virtual ICollection<Analysis> Analysis { get; set; } = new List<Analysis>();

    public virtual EvidenceBundle? EvidenceBundle { get; set; }
}
