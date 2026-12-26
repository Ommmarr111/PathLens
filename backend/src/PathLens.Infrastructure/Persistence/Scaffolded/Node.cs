using System;
using System.Collections.Generic;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class Node
{
    public string Id { get; set; } = null!;

    public string Type { get; set; } = null!;

    public virtual ICollection<Alias> Alias { get; set; } = new List<Alias>();

    public virtual ICollection<Interface> Interface { get; set; } = new List<Interface>();

    public virtual ICollection<Monitoring> MonitoringClientNodeNavigation { get; set; } = new List<Monitoring>();

    public virtual ICollection<Monitoring> MonitoringDatabaseNodeNavigation { get; set; } = new List<Monitoring>();

    public virtual ICollection<Monitoring> MonitoringDnsNodeNavigation { get; set; } = new List<Monitoring>();

    public virtual ICollection<Service> Service { get; set; } = new List<Service>();
}
