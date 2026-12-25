using System.Text.Json;
using System.Text.Json.Serialization;
using PathLens.Domain.Engine;

namespace PathLens.Infrastructure.Evidence;

/// <summary>
/// Reads and checks <c>config/rules.json</c> (Phase 2 Baseline §4.5). Unknown or missing keys and values that are not
/// above 0 stop the start-up with a message, like the metric catalogue.
/// </summary>
public static class RulesFile
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static RuleOptions LoadFile(string path) => Parse(File.ReadAllText(path), path);

    public static RuleOptions Parse(string json, string source = "rules file")
    {
        RuleOptions? rules;
        try
        {
            rules = JsonSerializer.Deserialize<RuleOptions>(json, JsonOptions);
        }
        catch (JsonException e)
        {
            throw new InvalidOperationException($"{source}: {e.Message}", e);
        }

        if (rules is null || string.IsNullOrWhiteSpace(rules.Version))
        {
            throw new InvalidOperationException($"{source}: 'version' is missing.");
        }

        var t = rules.Thresholds;
        var w = rules.Weights;
        var numbers = new Dictionary<string, double>
        {
            ["thresholds.latency_delta_ms"] = t.LatencyDeltaMs,
            ["thresholds.latency_delta_ratio"] = t.LatencyDeltaRatio,
            ["thresholds.loss_delta_pct"] = t.LossDeltaPct,
            ["thresholds.link_down_loss_pct"] = t.LinkDownLossPct,
            ["thresholds.util_pct"] = t.UtilPct,
            ["thresholds.qdisc_drops_per_s"] = t.QdiscDropsPerS,
            ["thresholds.cpu_delta_pct"] = t.CpuDeltaPct,
            ["thresholds.server_ms_ratio"] = t.ServerMsRatio,
            ["thresholds.outside_db_delta_ms"] = t.OutsideDbDeltaMs,
            ["thresholds.dns_delta_ms"] = t.DnsDeltaMs,
            ["weights.latency"] = w.Latency,
            ["weights.loss"] = w.Loss,
            ["weights.link_down"] = w.LinkDown,
            ["weights.utilisation"] = w.Utilisation,
            ["weights.qdisc_drops"] = w.QdiscDrops,
            ["weights.node_down"] = w.NodeDown,
            ["weights.unreachable"] = w.Unreachable,
            ["weights.cpu"] = w.Cpu,
            ["weights.db_time"] = w.DbTime,
            ["weights.dns_failed"] = w.DnsFailed,
            ["weights.dns_time"] = w.DnsTime,
            ["deviation_cap"] = rules.DeviationCap,
            ["off_path_factor"] = rules.OffPathFactor,
            ["layer_factor"] = rules.LayerFactor,
        };
        var bad = numbers.Where(n => !double.IsFinite(n.Value) || n.Value <= 0).Select(n => n.Key).ToList();
        if (bad.Count > 0)
        {
            throw new InvalidOperationException($"{source}: must be above 0: {string.Join(", ", bad)}.");
        }

        if (rules.OffPathFactor > 1)
        {
            throw new InvalidOperationException($"{source}: off_path_factor must be at most 1.");
        }

        if (rules.LayerFactor < 1)
        {
            throw new InvalidOperationException($"{source}: layer_factor must be at least 1.");
        }

        return rules;
    }
}
