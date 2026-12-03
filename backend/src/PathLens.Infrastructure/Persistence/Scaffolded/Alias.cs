using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Alias
{
    public string Alias1 { get; set; } = null!;

    public string NodeId { get; set; } = null!;

    public virtual Node Node { get; set; } = null!;
}
