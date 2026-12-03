using System;
using System.Collections.Generic;
using System.Net;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Interface
{
    public string Id { get; set; } = null!;

    public string NodeId { get; set; } = null!;

    public string Ifname { get; set; } = null!;

    public IPAddress Ip { get; set; } = null!;

    public virtual Link? LinkAInterface { get; set; }

    public virtual Link? LinkBInterface { get; set; }

    public virtual Node Node { get; set; } = null!;
}
