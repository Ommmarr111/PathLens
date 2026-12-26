using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Monitoring
{
    public string Service { get; set; } = null!;

    public string ClientNode { get; set; } = null!;

    public string? DatabaseNode { get; set; }

    public string? DnsNode { get; set; }

    public virtual Node ClientNodeNavigation { get; set; } = null!;

    public virtual Node? DatabaseNodeNavigation { get; set; }

    public virtual Node? DnsNodeNavigation { get; set; }

    public virtual Service ServiceNavigation { get; set; } = null!;
}
