using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class SlaDaily
{
    public DateOnly Day { get; set; }

    public string Service { get; set; } = null!;

    public double? UptimePct { get; set; }

    public string UptimeStatus { get; set; } = null!;

    public long ProbeSamples { get; set; }

    public int IncidentsOpened { get; set; }

    public int IncidentsResolved { get; set; }

    public double? MttrS { get; set; }

    public DateTime ComputedAt { get; set; }

    public virtual Service ServiceNavigation { get; set; } = null!;
}
