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
    public Task<StoredAnalysis> AddValidAsync(string incidentId, AnalysisResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        return AddAsync(
            incidentId,
            new Scaffolded.Analysis
            {
                BundleId = result.BundleId,
                AnalyzerKind = Text(result.Analyzer.Kind),
                AnalyzerName = result.Analyzer.Name,
                AnalyzerVersion = result.Analyzer.Version,
                Model = result.Analyzer.Model,
                Valid = true,
                Status = result.Status == AnalysisStatus.Ok ? "ok" : "insufficient_evidence",
                Layer = result.Layer.Value?.ToString().ToLowerInvariant(),
                DurationMs = result.DurationMs,
                ProducedAt = result.ProducedAt.UtcDateTime,
                Body = EvidenceJson.Serialize(result),
            },
            result.Analyzer.Kind,
            [],
            cancellationToken);
    }

    public Task<StoredAnalysis> AddAiAsync(string incidentId, string bundleId, AiAnswer answer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return AddAsync(incidentId, AiRow(bundleId, answer), AnalyzerKind.Ai, answer.Errors, cancellationToken);
    }

    /// <summary>
    /// The columns of an AI answer. The analyzer and the times are written by the AI service, so they are read from any
    /// result; status and layer are the model's own words, so only from a valid one.
    /// </summary>
    public static Scaffolded.Analysis AiRow(string bundleId, AiAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var row = new Scaffolded.Analysis
        {
            BundleId = bundleId,
            AnalyzerKind = Text(AnalyzerKind.Ai),
            Valid = answer.Valid,
            RawOutput = answer.RawOutput,
            Body = answer.ResultJson,
        };
        if (answer.ResultJson is null)
        {
            return row;
        }

        using var document = JsonDocument.Parse(answer.ResultJson);
        var result = document.RootElement;
        var analyzer = result.GetProperty("analyzer");
        row.AnalyzerName = analyzer.GetProperty("name").GetString();
        row.AnalyzerVersion = analyzer.GetProperty("version").GetString();
        row.Model = analyzer.GetProperty("model").GetString();
        row.DurationMs = result.GetProperty("duration_ms").GetDouble();
        row.ProducedAt = result.GetProperty("produced_at").GetDateTimeOffset().UtcDateTime;
        if (answer.Valid)
        {
            row.Status = result.GetProperty("status").GetString();
            row.Layer = result.GetProperty("layer").GetProperty("value").GetString();
        }

        return row;
    }

    private Task<StoredAnalysis> AddAsync(
        string incidentId, Scaffolded.Analysis row, AnalyzerKind kind, IReadOnlyList<string> errors, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync(async () =>
        {
            var count = await db.Analysis.CountAsync(a => a.IncidentId == incidentId && a.AnalyzerKind == row.AnalyzerKind, cancellationToken);
            var storedAt = time.GetUtcNow();
            row.AnalysisId = $"{incidentId}-{row.AnalyzerKind}-{count + 1}";
            row.IncidentId = incidentId;
            row.Errors = JsonSerializer.Serialize(errors);
            row.StoredAt = storedAt.UtcDateTime;
            db.Analysis.Add(row);
            await db.SaveChangesAsync(cancellationToken);
            return new StoredAnalysis(row.AnalysisId, incidentId, row.BundleId, kind, row.Valid, errors, row.Body, row.RawOutput, storedAt);
        });

    public Task<IReadOnlyList<string>> ListWithoutAiAsync(DateTimeOffset builtSince, CancellationToken cancellationToken) =>
        PlatformDb.CallAsync<IReadOnlyList<string>>(async () => await db.EvidenceBundle.AsNoTracking()
            .Where(b => b.CreatedAt >= builtSince.UtcDateTime && !db.Analysis.Any(a => a.BundleId == b.BundleId && a.AnalyzerKind == "ai"))
            .OrderBy(b => b.CreatedAt).ThenBy(b => b.IncidentId)
            .Select(b => b.IncidentId)
            .ToListAsync(cancellationToken));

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
