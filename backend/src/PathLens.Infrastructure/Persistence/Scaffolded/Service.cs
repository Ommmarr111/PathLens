using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Service
{
    public string Name { get; set; } = null!;

    public string NodeId { get; set; } = null!;

    public virtual ICollection<Incident> Incident { get; set; } = new List<Incident>();

    public virtual Node Node { get; set; } = null!;

    public virtual ICollection<SlaDaily> SlaDaily { get; set; } = new List<SlaDaily>();
}
