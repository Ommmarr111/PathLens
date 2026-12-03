using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using PathLens.Domain.Topology;
using PathLens.Infrastructure.Persistence.Scaffolded;

namespace PathLens.Infrastructure.Persistence;

/// <summary><see cref="IPathFinder"/> on the <c>topology_path</c> function (<c>/db/platform/003_topology_path.sql</c>).</summary>
public sealed class PathFinder(PlatformDbContext db) : IPathFinder
{
    public Task<IReadOnlyList<PathHop>> FindPathAsync(string fromNode, string toNode, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<PathHop>>(async () =>
        {
            // Interpolated values become SQL parameters.
            var rows = await db.Database.SqlQuery<HopRow>($"""
                SELECT hop_no AS "HopNo", link_id AS "LinkId", from_node AS "FromNode",
                       egress_interface AS "EgressInterface", ingress_interface AS "IngressInterface",
                       to_node AS "ToNode", capacity_mbps AS "CapacityMbps"
                FROM topology_path({fromNode}, {toNode})
                """).ToListAsync(cancellationToken);

            return rows
                .OrderBy(r => r.HopNo)
                .Select(r => new PathHop(r.HopNo, r.LinkId, r.FromNode, r.EgressInterface, r.IngressInterface, r.ToNode, r.CapacityMbps))
                .ToList();
        });

    private sealed class HopRow
    {
        public int HopNo { get; set; }

        public string LinkId { get; set; } = string.Empty;

        public string FromNode { get; set; } = string.Empty;

        public string EgressInterface { get; set; } = string.Empty;

        public string IngressInterface { get; set; } = string.Empty;

        public string ToNode { get; set; } = string.Empty;

        public int CapacityMbps { get; set; }
    }
}
