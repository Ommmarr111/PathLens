using System.Text.Json.Nodes;
using PathLens.Domain.Analysis;
using PathLens.Domain.Engine;
using PathLens.Domain.Evidence;
using PathLens.Infrastructure.Evidence;

namespace PathLens.UnitTests.Domain.Engine;

/// <summary>
/// The rule engine v1 (BE-16) on the AI-1 example bundle and on variants of it for faults 1 to 4. Every result is written
/// with its bundle to <c>$PATHLENS_BUNDLE_OUT</c>; CI runs <c>scripts/ai_contracts.py result</c> on each pair.
/// Example indices: links L2 (0), L3 (1), L4, L5, L6, L7; nodes R1, R2 (1), R3, checkout, database, dns.
/// </summary>
public class RuleEngineTests
{
    private static readonly DateTimeOffset ProducedAt = new(2027, 2, 10, 14, 7, 0, 184, TimeSpan.Zero);

    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static RuleOptions Rules() => RulesFile.LoadFile(Path.Combine(Fixtures, "config", "rules.json"));

    private static JsonNode Example() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(Fixtures, "contracts", "evidence-bundle.l3-delay.json")))!;

    /// <summary>The example with the L3 delay taken out: every L3 probe RTT back to its baseline.</summary>
    private static JsonNode Quiet()
    {
        var bundle = Example();
        foreach (var probe in bundle["links"]![1]!["probes"]!.AsArray())
        {
            var latency = probe!["latency_ms"]!;
            latency["current"] = latency["baseline"]!.GetValue<double>();
            latency["max"] = latency["baseline"]!.GetValue<double>();
        }

        return bundle;
    }

    private static (AnalysisResult Result, EvidenceBundle Bundle) Run(string name, JsonNode bundleJson)
    {
        var text = bundleJson.ToJsonString();
        var bundle = EvidenceJson.DeserializeBundle(text);
        var result = RuleEngine.Analyze(bundle, Rules(), ProducedAt);

        var folder = Environment.GetEnvironmentVariable("PATHLENS_BUNDLE_OUT") is { Length: > 0 } dir
            ? dir
            : Path.Combine(AppContext.BaseDirectory, "evidence-bundles");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"rules-{name}.bundle.json"), EvidenceJson.Serialize(bundle));
        File.WriteAllText(Path.Combine(folder, $"rules-{name}.result.json"), EvidenceJson.Serialize(result));
        return (result, bundle);
    }

    private static void Signal(JsonNode signal, double? baseline, double? current, double? max, string status = "ok")
    {
        signal["baseline"] = baseline;
        signal["current"] = current;
        signal["max"] = max;
        signal["status"] = status;
    }

    [Fact]
    public void Golden_L3DelayExample_Rank1L3Network()
    {
        var (result, bundle) = Run("l3-delay", Example());

        Assert.Equal(AnalysisStatus.Ok, result.Status);
        Assert.Equal(bundle.BundleId, result.BundleId);
        Assert.Equal(new AnalyzerInfo(AnalyzerKind.Rules, "pathlens-rules", "0.1.1", null), result.Analyzer);
        Assert.Equal(Layer.Network, result.Layer.Value);
        var top = result.Suspects[0];
        Assert.Equal((1, CandidateKind.Link, "L3", Layer.Network), (top.Rank, top.Kind, top.Id, top.Layer));
        Assert.Equal(["/links/1/probes/0/latency_ms", "/links/1/probes/1/latency_ms"], top.Evidence.Select(e => e.Pointer));
        Assert.Contains("rose from 0.402 ms to 200.614 ms", top.Evidence[0].Observation, StringComparison.Ordinal);
        Assert.Contains("L3", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void SameBundleTwice_SameResult()
    {
        var bundle = EvidenceJson.DeserializeBundle(Example().ToJsonString());

        var first = EvidenceJson.Serialize(RuleEngine.Analyze(bundle, Rules(), ProducedAt));
        var second = EvidenceJson.Serialize(RuleEngine.Analyze(bundle, Rules(), ProducedAt));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Fault1_LossOnL2_Rank1L2()
    {
        var bundle = Quiet();
        Signal(bundle["links"]![0]!["probes"]![0]!["loss_pct"]!, 0, 4.8, 10);

        var (result, _) = Run("f1-loss-l2", bundle);

        Assert.Equal(("L2", Layer.Network), (result.Suspects[0].Id, result.Suspects[0].Layer));
        Assert.Single(result.Suspects);
        Assert.Equal(1, result.Suspects[0].Confidence);
    }

    [Fact]
    public void Fault3_CongestionOnL3_Rank1L3()
    {
        var bundle = Quiet();
        Signal(bundle["links"]![1]!["utilisation"]![0]!["util_pct"]!, 3.1, 91.4, 98.7);
        Signal(bundle["links"]![1]!["probes"]![0]!["latency_ms"]!, 0.4, 35.2, 80.1);

        var (result, _) = Run("f3-congestion-l3", bundle);

        var top = result.Suspects[0];
        Assert.Equal("L3", top.Id);
        Assert.Contains(top.Evidence, e => e.Pointer == "/links/1/utilisation/0/util_pct");
    }

    [Fact]
    public void Fault4_L2Down_Rank1L2_BeforeTheUnreachableRouter()
    {
        var bundle = Quiet();
        foreach (var probe in bundle["links"]![0]!["probes"]!.AsArray())
        {
            Signal(probe!["loss_pct"]!, 0, 71.2, 100);
            Signal(probe["latency_ms"]!, null, null, null, "no_data");
        }

        bundle["nodes"]![1]!["reachability"] = new JsonObject { ["status"] = "unreachable", ["reasons"] = new JsonArray("probe_failed") };
        bundle["data_quality"]!["missing"]!.AsArray().Add("/links/0/probes/0/latency_ms");
        bundle["data_quality"]!["missing"]!.AsArray().Add("/links/0/probes/1/latency_ms");

        var (result, _) = Run("f4-down-l2", bundle);

        Assert.Equal(["L2", "R2"], result.Suspects.Select(s => s.Id));
        Assert.Contains("looks down", result.Suspects[0].Evidence[0].Observation, StringComparison.Ordinal);
        Assert.True(result.Suspects[0].Confidence > 0.9);
    }

    [Fact]
    public void CheckoutAtItsCpuLimit_IsASuspect()
    {
        // checkout may use 0.5 core (NW-12, D-065), so a saturated checkout reads about 50 %, never 100 %.
        var bundle = Quiet();
        Signal(bundle["nodes"]![3]!["cpu_pct"]!, 8.4, 42, 51);

        var (result, _) = Run("cpu-checkout", bundle);

        Assert.Equal("checkout", result.Suspects[0].Id);
    }

    [Fact]
    public void NothingOutOfNormal_InsufficientEvidence()
    {
        var (result, _) = Run("quiet", Quiet());

        Assert.Equal(AnalysisStatus.InsufficientEvidence, result.Status);
        Assert.Null(result.Layer.Value);
        Assert.Empty(result.Suspects);
    }

    [Fact]
    public void EveryProbeMissing_InsufficientEvidence()
    {
        var bundle = Example();
        foreach (var link in bundle["links"]!.AsArray())
        {
            foreach (var probe in link!["probes"]!.AsArray())
            {
                Signal(probe!["loss_pct"]!, null, null, null, "upstream_error");
                Signal(probe["latency_ms"]!, null, null, null, "upstream_error");
            }
        }

        var result = RuleEngine.Analyze(EvidenceJson.DeserializeBundle(bundle.ToJsonString()), Rules(), ProducedAt);

        Assert.Equal(AnalysisStatus.InsufficientEvidence, result.Status);
        Assert.Contains("probe", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void OffPathCandidate_ScoresLessThanTheSameFindingOnPath()
    {
        // L4 (to dns) is on no call path; L6 is on checkout -> database. Same latency rise on both.
        var bundle = Quiet();
        Signal(bundle["links"]![2]!["probes"]![0]!["latency_ms"]!, 0.4, 100.4, 101);
        Signal(bundle["links"]![4]!["probes"]![0]!["latency_ms"]!, 0.4, 100.4, 101);

        var (result, _) = Run("off-path", bundle);

        Assert.Equal(["L6", "L4"], result.Suspects.Select(s => s.Id));
        Assert.Equal(0.667, result.Suspects[0].Confidence);
        Assert.Equal(0.333, result.Suspects[1].Confidence);
    }
}
