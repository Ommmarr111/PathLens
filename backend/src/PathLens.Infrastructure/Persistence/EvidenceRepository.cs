using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using EvidenceBundle = PathLens.Domain.Evidence.EvidenceBundle;
using PathLens.Infrastructure.Evidence;


namespace PathLens.Infrastructure.Persistence;

/// <summary>
/// <see cref="IEvidenceRepository"/> on <c>evidence_bundle</c> (Guidelines Phase 2 Addendum §4). The stored body is the
/// JSON text the analyzers get; PostgreSQL <c>jsonb</c> keeps its content, not its spacing or key order.
/// </summary>
public sealed class EvidenceRepository(Scaffolded.PlatformDbContext db) : IEvidenceRepository
{
    public Task<string> SaveAsync(EvidenceBundle bundle, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(bundle);
            var body = EvidenceJson.Serialize(bundle);
            db.EvidenceBundle.Add(new Scaffolded.EvidenceBundle
            {
                BundleId = bundle.BundleId,
                IncidentId = bundle.Incident.IncidentId,
                CreatedAt = bundle.CreatedAt.UtcDateTime,
                Body = body,
            });
            await db.SaveChangesAsync(cancellationToken);
            return body;
        });

    public Task<StoredBundleLookup> FindByIncidentAsync(string incidentId, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            if (!await db.Incident.AsNoTracking().AnyAsync(i => i.IncidentId == incidentId, cancellationToken))
            {
                return new StoredBundleLookup(false, null);
            }

            var body = await db.EvidenceBundle.AsNoTracking()
                .Where(b => b.IncidentId == incidentId)
                .Select(b => b.Body)
                .FirstOrDefaultAsync(cancellationToken);
            return new StoredBundleLookup(true, body is null ? null : EvidenceJson.DeserializeBundle(body), body);
        });
}
