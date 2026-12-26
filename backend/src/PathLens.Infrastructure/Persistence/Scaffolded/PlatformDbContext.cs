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

    public virtual DbSet<Analysis> Analysis { get; set; }

    public virtual DbSet<AppUser> AppUser { get; set; }

    public virtual DbSet<EvidenceBundle> EvidenceBundle { get; set; }

    public virtual DbSet<Incident> Incident { get; set; }

    public virtual DbSet<Interface> Interface { get; set; }

    public virtual DbSet<Link> Link { get; set; }

    public virtual DbSet<Monitoring> Monitoring { get; set; }

    public virtual DbSet<Node> Node { get; set; }

    public virtual DbSet<Service> Service { get; set; }

    public virtual DbSet<SlaDaily> SlaDaily { get; set; }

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

        modelBuilder.Entity<Analysis>(entity =>
        {
            entity.HasKey(e => e.AnalysisId).HasName("analysis_pkey");

            entity.ToTable("analysis");

            entity.HasIndex(e => new { e.IncidentId, e.StoredAt }, "analysis_incident");

            entity.Property(e => e.AnalysisId).HasColumnName("analysis_id");
            entity.Property(e => e.AnalyzerKind).HasColumnName("analyzer_kind");
            entity.Property(e => e.AnalyzerName).HasColumnName("analyzer_name");
            entity.Property(e => e.AnalyzerVersion).HasColumnName("analyzer_version");
            entity.Property(e => e.Body)
                .HasColumnType("jsonb")
                .HasColumnName("body");
            entity.Property(e => e.BundleId).HasColumnName("bundle_id");
            entity.Property(e => e.DurationMs).HasColumnName("duration_ms");
            entity.Property(e => e.Errors)
                .HasDefaultValueSql("'[]'::jsonb")
                .HasColumnType("jsonb")
                .HasColumnName("errors");
            entity.Property(e => e.IncidentId).HasColumnName("incident_id");
            entity.Property(e => e.Layer).HasColumnName("layer");
            entity.Property(e => e.Model).HasColumnName("model");
            entity.Property(e => e.ProducedAt).HasColumnName("produced_at");
            entity.Property(e => e.RawOutput).HasColumnName("raw_output");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.StoredAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("stored_at");
            entity.Property(e => e.Valid).HasColumnName("valid");

            entity.HasOne(d => d.Bundle).WithMany(p => p.Analysis)
                .HasForeignKey(d => d.BundleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("analysis_bundle_id_fkey");

            entity.HasOne(d => d.Incident).WithMany(p => p.Analysis)
                .HasForeignKey(d => d.IncidentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("analysis_incident_id_fkey");
        });

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(e => e.Username).HasName("app_user_pkey");

            entity.ToTable("app_user");

            entity.Property(e => e.Username).HasColumnName("username");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("created_at");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.Role).HasColumnName("role");
        });

        modelBuilder.Entity<EvidenceBundle>(entity =>
        {
            entity.HasKey(e => e.BundleId).HasName("evidence_bundle_pkey");

            entity.ToTable("evidence_bundle");

            entity.HasIndex(e => e.IncidentId, "evidence_bundle_incident_id_key").IsUnique();

            entity.Property(e => e.BundleId).HasColumnName("bundle_id");
            entity.Property(e => e.Body)
                .HasColumnType("jsonb")
                .HasColumnName("body");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.IncidentId).HasColumnName("incident_id");

            entity.HasOne(d => d.Incident).WithOne(p => p.EvidenceBundle)
                .HasForeignKey<EvidenceBundle>(d => d.IncidentId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("evidence_bundle_incident_id_fkey");
        });

        modelBuilder.Entity<Incident>(entity =>
        {
            entity.HasKey(e => e.IncidentId).HasName("incident_pkey");

            entity.ToTable("incident");

            entity.HasIndex(e => new { e.AffectedService, e.Status }, "incident_one_open_per_service")
                .IsUnique()
                .HasFilter("(status = 'open'::text)");

            entity.HasIndex(e => e.OpenedAt, "incident_opened_at");

            entity.HasIndex(e => e.ResolvedAt, "incident_resolved_at");

            entity.Property(e => e.IncidentId).HasColumnName("incident_id");
            entity.Property(e => e.AffectedService).HasColumnName("affected_service");
            entity.Property(e => e.Detector).HasColumnName("detector");
            entity.Property(e => e.DetectorVersion).HasColumnName("detector_version");
            entity.Property(e => e.OpenedAt).HasColumnName("opened_at");
            entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.SymptomDescription).HasColumnName("symptom_description");
            entity.Property(e => e.SymptomKind).HasColumnName("symptom_kind");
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

        modelBuilder.Entity<Monitoring>(entity =>
        {
            entity.HasKey(e => e.Service).HasName("monitoring_pkey");

            entity.ToTable("monitoring");

            entity.Property(e => e.Service).HasColumnName("service");
            entity.Property(e => e.ClientNode).HasColumnName("client_node");
            entity.Property(e => e.DatabaseNode).HasColumnName("database_node");
            entity.Property(e => e.DnsNode).HasColumnName("dns_node");

            entity.HasOne(d => d.ClientNodeNavigation).WithMany(p => p.MonitoringClientNodeNavigation)
                .HasForeignKey(d => d.ClientNode)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("monitoring_client_node_fkey");

            entity.HasOne(d => d.DatabaseNodeNavigation).WithMany(p => p.MonitoringDatabaseNodeNavigation)
                .HasForeignKey(d => d.DatabaseNode)
                .HasConstraintName("monitoring_database_node_fkey");

            entity.HasOne(d => d.DnsNodeNavigation).WithMany(p => p.MonitoringDnsNodeNavigation)
                .HasForeignKey(d => d.DnsNode)
                .HasConstraintName("monitoring_dns_node_fkey");

            entity.HasOne(d => d.ServiceNavigation).WithOne(p => p.Monitoring)
                .HasForeignKey<Monitoring>(d => d.Service)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("monitoring_service_fkey");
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

        modelBuilder.Entity<SlaDaily>(entity =>
        {
            entity.HasKey(e => new { e.Day, e.Service }).HasName("sla_daily_pkey");

            entity.ToTable("sla_daily");

            entity.Property(e => e.Day).HasColumnName("day");
            entity.Property(e => e.Service).HasColumnName("service");
            entity.Property(e => e.ComputedAt).HasColumnName("computed_at");
            entity.Property(e => e.IncidentsOpened).HasColumnName("incidents_opened");
            entity.Property(e => e.IncidentsResolved).HasColumnName("incidents_resolved");
            entity.Property(e => e.MttrS).HasColumnName("mttr_s");
            entity.Property(e => e.ProbeSamples).HasColumnName("probe_samples");
            entity.Property(e => e.UptimePct).HasColumnName("uptime_pct");
            entity.Property(e => e.UptimeStatus).HasColumnName("uptime_status");
        });

        modelBuilder.Entity<TopologyMeta>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("topology_meta");

            entity.Property(e => e.LoadedAt)
                .HasDefaultValueSql("now()")
                .HasColumnName("loaded_at");
            entity.Property(e => e.Source)
                .HasDefaultValueSql("'file'::text")
                .HasColumnName("source");
            entity.Property(e => e.SourceHash).HasColumnName("source_hash");
            entity.Property(e => e.VersionLabel).HasColumnName("version_label");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
