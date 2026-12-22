using Microsoft.EntityFrameworkCore;
using Npgsql;
using PathLens.Application.Abstractions;
using PathLens.Domain.Metrics;
using PathLens.Domain.Reports;
using Row = PathLens.Infrastructure.Persistence.Scaffolded.SlaDaily;

namespace PathLens.Infrastructure.Persistence;

/// <summary><see cref="ISlaRepository"/> on <c>sla_daily</c> (Guidelines Phase 2 Addendum §4).</summary>
public sealed class SlaRepository(Scaffolded.PlatformDbContext db) : ISlaRepository
{
    public Task<DateOnly?> FindLastDayAsync(string service, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(() => db.SlaDaily.Where(d => d.Service == service).MaxAsync(d => (DateOnly?)d.Day, cancellationToken));

    public Task<bool> AddAsync(string service, SlaDay day, DateTimeOffset computedAt, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(day);
            var entry = db.SlaDaily.Add(new Row
            {
                Day = day.Day,
                Service = service,
                UptimePct = day.UptimePct,
                UptimeStatus = day.UptimeStatus == ValueStatus.Ok ? "ok" : "no_data",
                ProbeSamples = day.ProbeSamples,
                IncidentsOpened = day.IncidentsOpened,
                IncidentsResolved = day.IncidentsResolved,
                MttrS = day.MttrS,
                ComputedAt = computedAt.UtcDateTime,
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

    public Task<IReadOnlyList<SlaDay>> ListAsync(string service, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<SlaDay>>(async () =>
        {
            var rows = await db.SlaDaily.AsNoTracking()
                .Where(d => d.Service == service && d.Day >= from && d.Day <= to)
                .OrderBy(d => d.Day)
                .ToListAsync(cancellationToken);
            return rows
                .Select(d => new SlaDay(d.Day, d.UptimePct, d.ProbeSamples, d.IncidentsOpened, d.IncidentsResolved, d.MttrS))
                .ToList();
        });
}
