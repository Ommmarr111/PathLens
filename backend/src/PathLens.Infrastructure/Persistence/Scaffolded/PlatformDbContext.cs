using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace PathLens.Infrastructure.Persistence.Scaffolded;

public partial class PlatformDbContext : DbContext
{
    public PlatformDbContext(DbContextOptions<PlatformDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Alias> Alias { get; set; }

    public virtual DbSet<Interface> Interface { get; set; }

    public virtual DbSet<Link> Link { get; set; }

    public virtual DbSet<Node> Node { get; set; }

    public virtual DbSet<Service> Service { get; set; }

    public virtual DbSet<TopologyMeta> TopologyMeta { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Alias>(entity =>
        {
            entity.HasKey(e => e.Alias1).HasName("alias_pkey");

            entity.ToTable("alias");

            entity.Property(e => e.Alias1).HasColumnName("alias");
            entity.Property(e => e.NodeId).HasColumnName("node_id");

            entity.HasOne(d => d.Node).WithMany(p => p.Alias)
                .HasForeignKey(d => d.NodeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("alias_node_id_fkey");
        });

        modelBuilder.Entity<Interface>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("interface_pkey");

            entity.ToTable("interface");

            entity.HasIndex(e => e.Ip, "interface_ip_key").IsUnique();

            entity.HasIndex(e => new { e.NodeId, e.Ifname }, "interface_node_id_ifname_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Ifname).HasColumnName("ifname");
            entity.Property(e => e.Ip).HasColumnName("ip");
            entity.Property(e => e.NodeId).HasColumnName("node_id");

            entity.HasOne(d => d.Node).WithMany(p => p.Interface)
                .HasForeignKey(d => d.NodeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("interface_node_id_fkey");
        });

        modelBuilder.Entity<Link>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("link_pkey");

            entity.ToTable("link");

            entity.HasIndex(e => e.AInterfaceId, "link_a_interface_id_key").IsUnique();

            entity.HasIndex(e => e.BInterfaceId, "link_b_interface_id_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.AInterfaceId).HasColumnName("a_interface_id");
            entity.Property(e => e.BInterfaceId).HasColumnName("b_interface_id");
            entity.Property(e => e.CapacityMbps).HasColumnName("capacity_mbps");
            entity.Property(e => e.Subnet).HasColumnName("subnet");

            entity.HasOne(d => d.AInterface).WithOne(p => p.LinkAInterface)
                .HasForeignKey<Link>(d => d.AInterfaceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("link_a_interface_id_fkey");

            entity.HasOne(d => d.BInterface).WithOne(p => p.LinkBInterface)
                .HasForeignKey<Link>(d => d.BInterfaceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("link_b_interface_id_fkey");
        });

        modelBuilder.Entity<Node>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("node_pkey");

            entity.ToTable("node");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Type).HasColumnName("type");
        });

        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(e => e.Name).HasName("service_pkey");

            entity.ToTable("service");

            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.NodeId).HasColumnName("node_id");

            entity.HasOne(d => d.Node).WithMany(p => p.Service)
                .HasForeignKey(d => d.NodeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("service_node_id_fkey");
        });

        modelBuilder.Entity<TopologyMeta>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("topology_meta");

            entity.Property(e => e.LoadedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("loaded_at");
            entity.Property(e => e.SourceHash).HasColumnName("source_hash");
            entity.Property(e => e.VersionLabel).HasColumnName("version_label");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
