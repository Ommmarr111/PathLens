using System.Net;
using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using PathLens.Domain.Topology;
using PathLens.Infrastructure.Persistence.Scaffolded;

namespace PathLens.Infrastructure.Persistence;

/// <summary><see cref="ITopologyStore"/> on the tables of <c>/db/platform/001_schema.sql</c> (D-091).</summary>
public sealed class TopologyStore(PlatformDbContext db) : ITopologyStore
{
    private const string FileSource = "file";
    private const string UploadSource = "upload";

    public Task<int> ReplaceAsync(
        TopologyDefinition definition, string sourceHash, TopologySource source, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(definition);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            // One load at a time. Readers are not blocked.
            await db.Database.ExecuteSqlAsync($"LOCK TABLE topology_meta IN SHARE ROW EXCLUSIVE MODE", cancellationToken);

            await db.Monitoring.ExecuteDeleteAsync(cancellationToken);
            await db.Alias.ExecuteDeleteAsync(cancellationToken);
            await db.Service.ExecuteDeleteAsync(cancellationToken);
            await db.Link.ExecuteDeleteAsync(cancellationToken);
            await db.Interface.ExecuteDeleteAsync(cancellationToken);
            await db.Node.ExecuteDeleteAsync(cancellationToken);

            Add(definition);
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();

            // The newest row counts. clock_timestamp() is the time after the lock, so two loads keep their order.
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO topology_meta (version_label, source_hash, source, loaded_at)
                VALUES ({definition.Snapshot.VersionLabel}, {sourceHash}, {(source == TopologySource.File ? FileSource : UploadSource)}, clock_timestamp())
                """,
                cancellationToken);

            var watched = definition.Snapshot.Monitoring?.Service;
            var resolved = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE incident SET status = 'resolved', resolved_at = greatest(clock_timestamp(), opened_at + interval '1 microsecond')
                WHERE status = 'open' AND affected_service IS DISTINCT FROM {watched}
                """,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return resolved;
        });

    public Task<string?> FindLastFileHashAsync(CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(() => db.TopologyMeta.AsNoTracking()
            .Where(m => m.Source == FileSource)
            .OrderByDescending(m => m.LoadedAt)
            .Select(m => m.SourceHash)
            .FirstOrDefaultAsync(cancellationToken));

    private void Add(TopologyDefinition definition)
    {
        var topology = definition.Snapshot;
        db.Node.AddRange(topology.Nodes.Select(n => new Scaffolded.Node { Id = n.Id, Type = n.Type == NodeType.Router ? "router" : "host" }));
        db.Interface.AddRange(topology.Nodes.SelectMany(n => n.Interfaces)
            .Select(i => new Scaffolded.Interface { Id = i.Id, NodeId = i.NodeId, Ifname = i.Ifname, Ip = IPAddress.Parse(i.Ip) }));
        db.Link.AddRange(topology.Links.Select(l => new Scaffolded.Link
        {
            Id = l.Id,
            AInterfaceId = l.AInterfaceId,
            BInterfaceId = l.BInterfaceId,
            CapacityMbps = l.CapacityMbps,
            Subnet = l.Subnet is null ? null : IPNetwork.Parse(l.Subnet),
        }));
        db.Service.AddRange(topology.Nodes.SelectMany(n => n.Services.Select(s => new Scaffolded.Service { Name = s, NodeId = n.Id })));
        db.Alias.AddRange(definition.Aliases.Select(a => new Alias { Alias1 = a.Key, NodeId = a.Value }));
        if (topology.Monitoring is { } watched)
        {
            db.Monitoring.Add(new Scaffolded.Monitoring
            {
                Service = watched.Service,
                ClientNode = watched.ClientNode,
                DatabaseNode = watched.DatabaseNode,
                DnsNode = watched.DnsNode,
            });
        }
    }
}
