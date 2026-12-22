using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PathLens.Application.Abstractions;
using PathLens.Domain.Analysis;
using PathLens.Infrastructure.Evidence;

namespace PathLens.Infrastructure.Persistence;

/// <summary>
/// <see cref="IAnalysisRepository"/> on <c>analysis</c> (Guidelines Phase 2 Addendum §4). IDs are
/// <c>&lt;incident_id&gt;-&lt;kind&gt;-&lt;n&gt;</c>, n counting the incident's answers of that kind from 1.
/// </summary>
public sealed class AnalysisRepository(Scaffolded.PlatformDbContext db, TimeProvider time) : IAnalysisRepository
{
    public Task<StoredAnalysis> AddValidAsync(string incidentId, AnalysisResult result, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(result);
            var kind = Text(result.Analyzer.Kind);
            var count = await db.Analysis.CountAsync(a => a.IncidentId == incidentId && a.AnalyzerKind == kind, cancellationToken);
            var body = EvidenceJson.Serialize(result);
            var storedAt = time.GetUtcNow();
            var row = new Scaffolded.Analysis
            {
                AnalysisId = $"{incidentId}-{kind}-{count + 1}",
                IncidentId = incidentId,
                BundleId = result.BundleId,
                AnalyzerKind = kind,
                AnalyzerName = result.Analyzer.Name,
                AnalyzerVersion = result.Analyzer.Version,
                Model = result.Analyzer.Model,
                Valid = true,
                Errors = "[]",
                Status = result.Status == AnalysisStatus.Ok ? "ok" : "insufficient_evidence",
                Layer = result.Layer.Value?.ToString().ToLowerInvariant(),
                DurationMs = result.DurationMs,
                ProducedAt = result.ProducedAt.UtcDateTime,
                StoredAt = storedAt.UtcDateTime,
                Body = body,
            };
            db.Analysis.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            return new StoredAnalysis(row.AnalysisId, incidentId, result.BundleId, result.Analyzer.Kind, true, [], body, null, storedAt);
        });

    public Task<IReadOnlyList<StoredAnalysis>> ListAsync(string incidentId, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<StoredAnalysis>>(async () =>
        {
            var rows = await db.Analysis.AsNoTracking()
                .Where(a => a.IncidentId == incidentId && (a.AnalyzerKind == "rules" || a.AnalyzerKind == "ai"))
                .OrderBy(a => a.StoredAt).ThenBy(a => a.AnalysisId)
                .ToListAsync(cancellationToken);
            return rows.Select(a => new StoredAnalysis(
                a.AnalysisId,
                a.IncidentId,
                a.BundleId,
                Enum.Parse<AnalyzerKind>(a.AnalyzerKind, ignoreCase: true),
                a.Valid,
                JsonSerializer.Deserialize<List<string>>(a.Errors) ?? [],
                a.Body,
                a.RawOutput,
                new DateTimeOffset(a.StoredAt, TimeSpan.Zero))).ToList();
        });

    private static string Text(AnalyzerKind kind) => kind.ToString().ToLowerInvariant();
}
