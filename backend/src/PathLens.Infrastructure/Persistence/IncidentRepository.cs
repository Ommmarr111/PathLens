using Microsoft.EntityFrameworkCore;
using Npgsql;
using PathLens.Application.Abstractions;
using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;
using PathLens.Infrastructure.Evidence;
using Row = PathLens.Infrastructure.Persistence.Scaffolded.Incident;

namespace PathLens.Infrastructure.Persistence;

/// <summary>
/// <see cref="IIncidentRepository"/> on <c>incident</c> (Guidelines Phase 2 Addendum §4). Every change is one SQL
/// statement that checks the current state itself, so a second back-end or a retry cannot open or resolve twice.
/// </summary>
public sealed class IncidentRepository(Scaffolded.PlatformDbContext db) : IIncidentRepository
{
    private const string OpenStatus = "open";
    private const string ResolvedStatus = "resolved";

    public Task<Incident?> FindOpenAsync(string service, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var row = await db.Incident.AsNoTracking()
                .SingleOrDefaultAsync(i => i.AffectedService == service && i.Status == OpenStatus, cancellationToken);
            return row is null ? null : ToDomain(row);
        });

    public Task<bool> OpenAsync(Incident incident, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(incident);
            var entry = db.Incident.Add(new Row
            {
                IncidentId = incident.IncidentId,
                AffectedService = incident.AffectedService,
                SymptomKind = Text(incident.Symptom.Kind),
                SymptomDescription = incident.Symptom.Description,
                Status = OpenStatus,
                OpenedAt = incident.OpenedAt.UtcDateTime,
                Detector = incident.Detector.Name,
                DetectorVersion = incident.Detector.Version,
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return true;
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return false;
            }
            finally
            {
                entry.State = EntityState.Detached;
            }
        });

    public Task<bool> ChangeSymptomAsync(string incidentId, Symptom symptom, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(symptom);
            var kind = Text(symptom.Kind);
            return await db.Incident
                .Where(i => i.IncidentId == incidentId && i.Status == OpenStatus && i.EvidenceBundle == null)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(i => i.SymptomKind, kind).SetProperty(i => i.SymptomDescription, symptom.Description),
                    cancellationToken) == 1;
        });

    public Task<bool> ResolveAsync(string incidentId, DateTimeOffset resolvedAt, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            DateTime? time = resolvedAt.UtcDateTime;
            return await db.Incident
                .Where(i => i.IncidentId == incidentId && i.Status == OpenStatus)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(i => i.Status, ResolvedStatus).SetProperty(i => i.ResolvedAt, time),
                    cancellationToken) == 1;
        });

    public Task<IReadOnlyList<Incident>> ListWithoutEvidenceAsync(DateTimeOffset openedFrom, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<Incident>>(async () =>
        {
            var from = openedFrom.UtcDateTime;
            var rows = await db.Incident.AsNoTracking()
                .Where(i => i.OpenedAt >= from && i.EvidenceBundle == null)
                .OrderBy(i => i.OpenedAt)
                .ToListAsync(cancellationToken);
            return rows.Select(ToDomain).ToList();
        });

    public Task<IReadOnlyList<Incident>> ListEarlierAsync(
        string service, DateTimeOffset openFrom, DateTimeOffset openedBefore, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<Incident>>(async () =>
        {
            var (from, before) = (openFrom.UtcDateTime, openedBefore.UtcDateTime);
            var rows = await db.Incident.AsNoTracking()
                .Where(i => i.AffectedService == service && i.OpenedAt < before && (i.ResolvedAt == null || i.ResolvedAt >= from))
                .OrderBy(i => i.OpenedAt)
                .ToListAsync(cancellationToken);
            return rows.Select(ToDomain).ToList();
        });

    public Task<IReadOnlyList<IncidentSummary>> ListAsync(
        IncidentStatus? status, DateTimeOffset start, DateTimeOffset end, int limit, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var (from, to) = (start.UtcDateTime, end.UtcDateTime);
            var query = db.Incident.AsNoTracking().Where(i => i.OpenedAt >= from && i.OpenedAt <= to);
            if (status is { } wanted)
            {
                var text = wanted == IncidentStatus.Open ? OpenStatus : ResolvedStatus;
                query = query.Where(i => i.Status == text);
            }

            return await SummariesAsync(
                query.OrderByDescending(i => i.OpenedAt).ThenByDescending(i => i.IncidentId).Take(limit), cancellationToken);
        });

    public Task<IncidentSummary?> FindAsync(string incidentId, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
            (await SummariesAsync(db.Incident.AsNoTracking().Where(i => i.IncidentId == incidentId), cancellationToken)).SingleOrDefault());

    public Task<IReadOnlyList<TimeSpan>> ListResolutionTimesAsync(
        string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<TimeSpan>>(async () =>
        {
            var (from, to) = (start.UtcDateTime, end.UtcDateTime);
            var rows = await db.Incident.AsNoTracking()
                .Where(i => i.AffectedService == service && i.ResolvedAt >= from && i.ResolvedAt <= to)
                .Select(i => new { i.OpenedAt, i.ResolvedAt })
                .ToListAsync(cancellationToken);
            return rows.Select(r => r.ResolvedAt!.Value - r.OpenedAt).ToList();
        });

    public Task<int> CountOpenedAsync(string service, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var (from, to) = (start.UtcDateTime, end.UtcDateTime);
            return await db.Incident.CountAsync(i => i.AffectedService == service && i.OpenedAt >= from && i.OpenedAt <= to, cancellationToken);
        });

    public Task<int> CountOpenAtAsync(string service, DateTimeOffset time, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var at = time.UtcDateTime;
            return await db.Incident.CountAsync(
                i => i.AffectedService == service && i.OpenedAt <= at && (i.ResolvedAt == null || i.ResolvedAt > at), cancellationToken);
        });

    private async Task<IReadOnlyList<IncidentSummary>> SummariesAsync(IQueryable<Row> query, CancellationToken cancellationToken)
    {
        var found = await query.Select(i => new { Row = i, EvidenceReady = i.EvidenceBundle != null }).ToListAsync(cancellationToken);
        var ids = found.Select(f => f.Row.IncidentId).ToList();
        var results = await db.Analysis.AsNoTracking()
            .Where(a => ids.Contains(a.IncidentId) && a.AnalyzerKind == "rules" && a.Valid)
            .Select(a => new { a.IncidentId, a.AnalysisId, a.StoredAt, a.Body })
            .ToListAsync(cancellationToken);
        var latest = results
            .GroupBy(a => a.IncidentId, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(a => a.StoredAt).ThenBy(a => a.AnalysisId, StringComparer.Ordinal).Last().Body!,
                StringComparer.Ordinal);

        return found
            .Select(f => new IncidentSummary(
                ToDomain(f.Row),
                latest.TryGetValue(f.Row.IncidentId, out var body) && EvidenceJson.TopSuspectOf(body) is { } top
                    ? new TopSuspect(AnalyzerKind.Rules, top.Kind, top.Id, top.Layer, top.Confidence)
                    : null,
                f.EvidenceReady))
            .ToList();
    }

    private static Incident ToDomain(Row row) => new(
        row.IncidentId,
        row.AffectedService,
        new Symptom(Enum.Parse<SymptomKind>(row.SymptomKind, ignoreCase: true), row.SymptomDescription),
        new DateTimeOffset(row.OpenedAt, TimeSpan.Zero),
        row.ResolvedAt is { } resolved ? new DateTimeOffset(resolved, TimeSpan.Zero) : null,
        new DetectorInfo(row.Detector, row.DetectorVersion));

    private static string Text(SymptomKind kind) => kind.ToString().ToLowerInvariant();
}
