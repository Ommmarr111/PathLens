using System.Data;
using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using PathLens.Domain.Topology;
using PathLens.Infrastructure.Persistence.Scaffolded;
using DomainInterface = PathLens.Domain.Topology.Interface;
using DomainLink = PathLens.Domain.Topology.Link;
using DomainMonitoring = PathLens.Domain.Topology.Monitoring;
using DomainNode = PathLens.Domain.Topology.Node;
using DomainTopologyMeta = PathLens.Domain.Topology.TopologyMeta;

namespace PathLens.Infrastructure.Persistence;

/// <summary>
/// <see cref="ITopologyRepository"/> on the platform database. EF entities never leave this class:
/// they are turned into Domain types here (Guidelines §3). Read-only, no tracking.
/// </summary>
public sealed class TopologyRepository(PlatformDbContext db) : ITopologyRepository
{
    public Task<DomainTopologyMeta?> GetMetaAsync(CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var meta = await db.TopologyMeta.AsNoTracking()
                .OrderByDescending(m => m.LoadedAt)
                .FirstOrDefaultAsync(cancellationToken);
            return meta is null
                ? null
                : new DomainTopologyMeta(meta.VersionLabel, meta.SourceHash, new DateTimeOffset(DateTime.SpecifyKind(meta.LoadedAt, DateTimeKind.Utc)));
        });

    public Task<TopologySnapshot> GetTopologyAsync(CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            // One snapshot for all the queries: a topology that is replaced in between (TopologyStore) is not seen half.
            await using var snapshot = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;
            var meta = await GetMetaAsync(cancellationToken);
            var monitoring = await GetMonitoringAsync(cancellationToken);
            var nodes = await db.Node.AsNoTracking()
                .Include(n => n.Interface).ThenInclude(i => i.LinkAInterface)
                .Include(n => n.Interface).ThenInclude(i => i.LinkBInterface)
                .Include(n => n.Service)
                .AsSplitQuery()
                .ToListAsync(cancellationToken);
            var links = await db.Link.AsNoTracking().ToListAsync(cancellationToken);

            return new TopologySnapshot(
                meta?.VersionLabel,
                nodes.OrderBy(n => n.Type == "router" ? 0 : 1).ThenBy(n => n.Id, StringComparer.Ordinal).Select(ToDomain).ToList(),
                links.OrderBy(l => l.Id.Length).ThenBy(l => l.Id, StringComparer.Ordinal).Select(ToDomain).ToList(),
                monitoring);
        });

    public Task<DomainMonitoring?> GetMonitoringAsync(CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(() => db.Monitoring.AsNoTracking()
            .Select(m => new DomainMonitoring(m.Service, m.ServiceNavigation.NodeId, m.ClientNode, m.DatabaseNode, m.DnsNode))
            .SingleOrDefaultAsync(cancellationToken));

    public Task<bool> NodeExistsAsync(string nodeId, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(() => db.Node.AsNoTracking().AnyAsync(n => n.Id == nodeId, cancellationToken));

    public Task<IReadOnlyDictionary<string, string>> ResolveAliasesAsync(
        IReadOnlyCollection<string> aliases, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyDictionary<string, string>>(async () =>
        {
            if (aliases.Count == 0)
            {
                return new Dictionary<string, string>();
            }

            var names = aliases.Distinct(StringComparer.Ordinal).ToList();
            // PostgreSQL text equality is exact and case-sensitive (Baseline §4.1).
            return await db.Alias.AsNoTracking()
                .Where(a => names.Contains(a.Alias1))
                .ToDictionaryAsync(a => a.Alias1, a => a.NodeId, StringComparer.Ordinal, cancellationToken);
        });

    public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetAliasesAsync(
        IReadOnlyCollection<string> nodeIds, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyDictionary<string, IReadOnlyList<string>>>(async () =>
        {
            if (nodeIds.Count == 0)
            {
                return new Dictionary<string, IReadOnlyList<string>>();
            }

            var ids = nodeIds.Distinct(StringComparer.Ordinal).ToList();
            var rows = await db.Alias.AsNoTracking()
                .Where(a => ids.Contains(a.NodeId))
                .Select(a => new { a.NodeId, a.Alias1 })
                .ToListAsync(cancellationToken);
            return rows
                .GroupBy(r => r.NodeId, StringComparer.Ordinal)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<string>)g.Select(r => r.Alias1).Order(StringComparer.Ordinal).ToList(),
                    StringComparer.Ordinal);
        });

    private static DomainNode ToDomain(Scaffolded.Node node) => new(
        node.Id,
        node.Type == "router" ? NodeType.Router : NodeType.Host,
        node.Service.Select(s => s.Name).Order(StringComparer.Ordinal).ToList(),
        node.Interface
            .OrderBy(i => i.Id, StringComparer.Ordinal)
            .Select(i => new DomainInterface(
                i.Id,
                i.NodeId,
                i.Ifname,
                i.Ip.ToString(),
                // The seed makes every interface an end of exactly one link (D-021).
                (i.LinkAInterface ?? i.LinkBInterface)?.Id
                    ?? throw new InvalidOperationException($"Interface {i.Id} is not an end of any link.")))
            .ToList());

    private static DomainLink ToDomain(Scaffolded.Link link) => new(
        link.Id,
        link.AInterfaceId,
        link.BInterfaceId,
        link.CapacityMbps,
        link.Subnet?.ToString());
}
