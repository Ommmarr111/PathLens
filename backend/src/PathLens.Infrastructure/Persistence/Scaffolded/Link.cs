using System;
using System.Collections.Generic;
using System.Net;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Link
{
    public string Id { get; set; } = null!;

    public string AInterfaceId { get; set; } = null!;

    public string BInterfaceId { get; set; } = null!;

    public int CapacityMbps { get; set; }

    public IPNetwork? Subnet { get; set; }

    public virtual Interface AInterface { get; set; } = null!;

    public virtual Interface BInterface { get; set; } = null!;
}
