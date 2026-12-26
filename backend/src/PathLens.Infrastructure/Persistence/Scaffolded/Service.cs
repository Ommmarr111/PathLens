using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Service
{
    public string Name { get; set; } = null!;

    public string NodeId { get; set; } = null!;

    public virtual Monitoring? Monitoring { get; set; }

    public virtual Node Node { get; set; } = null!;
}
