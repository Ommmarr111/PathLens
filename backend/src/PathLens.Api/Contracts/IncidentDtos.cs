using PathLens.Application.Abstractions;
using PathLens.Application.Incidents;
using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Incidents;

namespace PathLens.Api.Contracts;

/// <summary>OpenAPI v1.1 <c>Incident</c>.</summary>
public record IncidentDto(
    string IncidentId,
    string AffectedService,
    SymptomDto Symptom,
    IncidentStatus Status,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ResolvedAt,
    double? DurationS,
    DetectorDto Detector,
    TopSuspectDto? TopSuspect)
{
    public static IncidentDto Of(IncidentSummary summary)
    {
        var i = summary.Incident;
        return new IncidentDto(
            i.IncidentId,
            i.AffectedService,
            new SymptomDto(i.Symptom.Kind, i.Symptom.Description),
            i.Status,
            i.OpenedAt,
            i.ResolvedAt,
            (i.ResolvedAt - i.OpenedAt)?.TotalSeconds,
            new DetectorDto(i.Detector.Name, i.Detector.Version),
            summary.TopSuspect is { } top ? new TopSuspectDto(top.AnalyzerKind, top.Kind, top.Id, top.Layer, top.Confidence) : null);
    }
}

/// <summary>OpenAPI v1.1 <c>Symptom</c>.</summary>
public sealed record SymptomDto(SymptomKind Kind, string Description);

/// <summary>OpenAPI v1.1 <c>Detector</c>.</summary>
public sealed record DetectorDto(string Name, string Version);

/// <summary>OpenAPI v1.1 <c>TopSuspect</c>.</summary>
public sealed record TopSuspectDto(AnalyzerKind AnalyzerKind, CandidateKind Kind, string Id, Layer Layer, double Confidence);

/// <summary>OpenAPI v1.1 <c>IncidentList</c>.</summary>
public sealed record IncidentListDto(IReadOnlyList<IncidentDto> Incidents, bool Truncated)
{
    public static IncidentListDto Of(IncidentPage page) => new(page.Incidents.Select(IncidentDto.Of).ToList(), page.Truncated);
}

/// <summary>OpenAPI v1.1 <c>IncidentDetail</c>.</summary>
public sealed record IncidentDetailDto : IncidentDto
{
    private IncidentDetailDto(IncidentDto incident)
        : base(incident)
    {
    }

    public required bool EvidenceReady { get; init; }

    public required LatestAnalysesDto LatestAnalyses { get; init; }

    public static IncidentDetailDto Of(IncidentDetail detail) => new(IncidentDto.Of(detail.Summary))
    {
        EvidenceReady = detail.Summary.EvidenceReady,
        LatestAnalyses = new LatestAnalysesDto(
            detail.LatestRules is null ? null : AnalysisDto.Of(detail.LatestRules),
            detail.LatestAi is null ? null : AnalysisDto.Of(detail.LatestAi)),
    };
}

/// <summary>OpenAPI v1.1 <c>IncidentDetail.latest_analyses</c>.</summary>
public sealed record LatestAnalysesDto(AnalysisDto? Rules, AnalysisDto? Ai);

/// <summary>OpenAPI v1.1 <c>AnalysisList</c>.</summary>
public sealed record AnalysisListDto(IReadOnlyList<AnalysisDto> Analyses)
{
    public static AnalysisListDto Of(IReadOnlyList<StoredAnalysis> analyses) => new(analyses.Select(AnalysisDto.Of).ToList());
}
