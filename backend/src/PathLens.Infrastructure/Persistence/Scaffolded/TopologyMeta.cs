using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class TopologyMeta
{
    public string? VersionLabel { get; set; }

    public string SourceHash { get; set; } = null!;

    public DateTime LoadedAt { get; set; }

    public string Source { get; set; } = null!;
}
