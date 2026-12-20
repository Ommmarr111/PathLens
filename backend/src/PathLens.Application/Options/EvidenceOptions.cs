using System.ComponentModel.DataAnnotations;
using PathLens.Domain.Evidence;

namespace PathLens.Application.Options;

/// <summary>
/// <c>Evidence:*</c>: how the evidence builder picks windows and components (Phase 2 Baseline §4.4, Addendum §8, D-060).
/// Lists are comma separated, like <c>Analysis:AutoAnalyzers</c>.
/// </summary>
public sealed class EvidenceOptions : IValidatableObject
{
    public const string SectionName = "Evidence";

    /// <summary>Length of the baseline window.</summary>
    [Range(1, 86_400)]
    public int BaselineSeconds { get; set; } = 300;

    /// <summary>Quiet gap between the end of the baseline window and the start of the incident window.</summary>
    [Range(0, 86_400)]
    public int BaselineGapSeconds { get; set; } = 30;

    /// <summary>The incident window starts this long before <c>opened_at</c> (the detection window, <c>Detection:WindowSeconds</c>).</summary>
    [Range(0, 86_400)]
    public int IncidentLeadSeconds { get; set; } = 15;

    /// <summary>The node the users call the affected service from (first path: client → service).</summary>
    [Required]
    public string ClientNode { get; set; } = "client";

    /// <summary>Nodes the affected service calls; one path from the service's node to each.</summary>
    public string DependsOn { get; set; } = "database";

    /// <summary>Hosts of other services the affected service needs, with no path of their own (the resolver).</summary>
    public string ExtraHosts { get; set; } = "dns";

    /// <summary>Layer of each host candidate, <c>node=layer</c>. Routers and links are always <c>network</c>.</summary>
    [Required]
    public string HostLayers { get; set; } = "checkout=application,database=database,dns=dns";

    /// <summary>At most this many traces are read per window; more is noted in <c>data_quality.notes</c>.</summary>
    [Range(1, 10_000)]
    public int MaxTracesPerWindow { get; set; } = 500;

    public IReadOnlyList<string> DependsOnNodes => Split(DependsOn);

    public IReadOnlyList<string> ExtraHostNodes => Split(ExtraHosts);

    /// <summary><see cref="HostLayers"/> parsed; call only after validation.</summary>
    public IReadOnlyDictionary<string, Layer> HostLayerMap =>
        Split(HostLayers).Select(ParseLayer).ToDictionary(p => p.Node, p => p.Layer!.Value, StringComparer.Ordinal);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var bad = Split(HostLayers ?? string.Empty).Where(entry => ParseLayer(entry).Layer is null).ToList();
        if (bad.Count > 0)
        {
            yield return new ValidationResult(
                $"HostLayers entries must be node=layer with layer application, database or dns: {string.Join(", ", bad)}.",
                [nameof(HostLayers)]);
        }
    }

    private static IReadOnlyList<string> Split(string? value) =>
        (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static (string Node, Layer? Layer) ParseLayer(string entry)
    {
        var parts = entry.Split('=', 2, StringSplitOptions.TrimEntries);
        Layer? layer = parts.Length == 2 && parts[0].Length > 0 ? parts[1] switch
        {
            "application" => Layer.Application,
            "database" => Layer.Database,
            "dns" => Layer.Dns,
            _ => null,
        } : null;
        return (parts[0], layer);
    }
}
