using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class EvidenceBundle
{
    public string BundleId { get; set; } = null!;

    public string IncidentId { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public string Body { get; set; } = null!;

    public virtual ICollection<Analysis> Analysis { get; set; } = new List<Analysis>();

    public virtual Incident Incident { get; set; } = null!;
}
