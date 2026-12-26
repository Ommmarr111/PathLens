using System.Text.Json.Nodes;
using PathLens.Domain.Analysis;
using PathLens.Domain.Engine;
using PathLens.Domain.Evidence;
using PathLens.Infrastructure.Evidence;

namespace PathLens.UnitTests.Domain.Engine;

/// <summary>
/// The rule engine (BE-16, BE-18) on the AI-1 example bundle and on variants of it for faults 1 to 8. Every result is written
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

        // The example has no measured split and a slow client_ms from the delay; the layer rules need both windows measured.
        Calls(bundle, server: (1.187, 1.2), outside: (0.6, 0.62));
        return bundle;
    }

    /// <summary>p95 of server_ms and outside_db_ms, before and during the incident; every other number follows it.</summary>
    private static void Calls(JsonNode bundle, (double Before, double Now) server, (double Before, double Now) outside)
    {
        static JsonObject Stats(double p95) => new()
        {
            ["count"] = 900,
            ["error_count"] = 0,
            ["p50"] = p95 / 2,
            ["p95"] = p95,
            ["max"] = p95 * 2,
        };
        static JsonObject Both((double Before, double Now) p95) => new() { ["baseline"] = Stats(p95.Before), ["current"] = Stats(p95.Now) };

        var calls = bundle["db_calls"]!;
        calls["server_ms_source"] = "pg_log";
        calls["server_ms"] = Both(server);
        calls["outside_db_ms"] = Both(outside);
        calls["client_ms"] = Both((server.Before + outside.Before, server.Now + outside.Now));
    }

    private static void WithoutPings(JsonNode bundle)
    {
        var missing = bundle["data_quality"]!["missing"]!.AsArray();
        var links = bundle["links"]!.AsArray();
        for (var i = 0; i < links.Count; i++)
        {
            var probes = links[i]!["probes"]!.AsArray();
            for (var j = 0; j < probes.Count; j++)
            {
                foreach (var name in new[] { "loss_pct", "latency_ms" })
                {
                    Signal(probes[j]![name]!, null, null, null, "upstream_error");
                    if (!missing.Any(m => m!.GetValue<string>() == $"/links/{i}/probes/{j}/{name}"))
                    {
                        missing.Add($"/links/{i}/probes/{j}/{name}");
                    }
                }
            }
        }
    }

    private static void Dns(JsonNode bundle, double success, double lookupMs)
    {
        Signal(bundle["service_probes"]!["dns"]!["success_pct"]!, 100, success, 100);
        Signal(bundle["service_probes"]!["dns"]!["lookup_ms"]!, 0.4, lookupMs, lookupMs);
    }

    private static (AnalysisResult Result, EvidenceBundle Bundle) Run(string name, JsonNode bundleJson)
    {
        // A value that a test filled in is no longer missing.
        var missing = bundleJson["data_quality"]!["missing"]!.AsArray();
        foreach (var pointer in missing.Select(m => m!.GetValue<string>()).ToList())
        {
            var node = pointer.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Aggregate(bundleJson, (at, key) => int.TryParse(key, out var index) ? at[index]! : at[key]!);
            if (node is JsonObject signal && signal["status"]?.GetValue<string>() == "ok")
            {
                missing.Remove(missing.First(m => m!.GetValue<string>() == pointer));
            }
        }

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
        Assert.Equal(new AnalyzerInfo(AnalyzerKind.Rules, "pathlens-rules", "0.3.1", null), result.Analyzer);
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

    [Theory]
    [InlineData(71.2, 100, "looks down")]
    [InlineData(60.2, 96.667, "no value from before the incident is known")]
    public void LossWithoutABaseline_CountsFromZero(double current, double max, string observation)
    {
        // The network had just started when L2 was cut: no probe value from before.
        var bundle = Quiet();
        foreach (var probe in bundle["links"]!.AsArray().SelectMany(l => l!["probes"]!.AsArray()))
        {
            Signal(probe!["loss_pct"]!, null, 0, 0, "no_data");
            Signal(probe["latency_ms"]!, null, 0.4, 0.5, "no_data");
        }

        Signal(bundle["links"]![0]!["probes"]![0]!["loss_pct"]!, null, current, max, "no_data");

        var (result, _) = Run($"loss-no-baseline-{current:0}", bundle);

        Assert.Equal("L2", Assert.Single(result.Suspects).Id);
        Assert.Contains(observation, result.Suspects[0].Evidence[0].Observation, StringComparison.Ordinal);
        Assert.DoesNotContain("No link probe was measured", result.Summary, StringComparison.Ordinal);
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
    public void EveryProbeMissing_NothingElseWrong_InsufficientEvidence()
    {
        var bundle = Example();
        WithoutPings(bundle);

        var (result, _) = Run("no-pings", bundle);

        Assert.Equal(AnalysisStatus.InsufficientEvidence, result.Status);
        Assert.Contains("probe", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryProbeMissing_AFullLinkIsStillFound()
    {
        var bundle = Quiet();
        WithoutPings(bundle);
        Signal(bundle["links"]![1]!["utilisation"]![0]!["util_pct"]!, 3.1, 91.4, 98.7);

        var (result, _) = Run("full-l3-no-pings", bundle);

        Assert.Equal("L3", Assert.Single(result.Suspects).Id);
        Assert.Contains("No link probe was measured", result.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryProbeMissing_TimeLostOutsideTheDatabase_DoesNotBlameTheDatabase()
    {
        // Measured in the lab with 200 ms on L2: server_ms p95 tripled, but from 0.5 ms, while the calls lost 600 ms outside.
        var bundle = Quiet();
        WithoutPings(bundle);
        Calls(bundle, server: (0.5, 1.6), outside: (1, 605));

        var (result, _) = Run("slow-way-no-pings", bundle);

        Assert.Equal(AnalysisStatus.InsufficientEvidence, result.Status);
    }

    [Theory]
    [InlineData(0.1, 14.3, true)]       // a cable in the lab, 15 ms of delay
    [InlineData(0.1, 4.9, false)]
    [InlineData(60, 74.2, false)]       // the same rise is normal on a long line
    [InlineData(60, 91, true)]
    public void LatencyLimit_DependsOnTheNormalTimeOfTheLink(double before, double now, bool found)
    {
        var bundle = Quiet();
        Signal(bundle["links"]![1]!["probes"]![0]!["latency_ms"]!, before, now, now);

        var (result, _) = Run($"latency-{before}-{now}", bundle);

        Assert.Equal(found ? ["L3"] : [], result.Suspects.Select(s => s.Id));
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

    [Fact]
    public void Fault5_DnsStopped_BlamesDns()
    {
        var bundle = Quiet();
        Dns(bundle, success: 12, lookupMs: 0.4);

        var (result, _) = Run("f5-dns-stop", bundle);

        var top = Assert.Single(result.Suspects);
        Assert.Equal((CandidateKind.Node, "dns", Layer.Dns), (top.Kind, top.Id, top.Layer));
        Assert.Equal(["/service_probes/dns/success_pct", "/service_probes/dns"], top.Evidence.Select(e => e.Pointer));
    }

    [Fact]
    public void Fault5_SlowDnsServer_BlamesDns()
    {
        // The program is slow. The kernel of the dns host still answers pings at once, so L4 is normal.
        var bundle = Quiet();
        Dns(bundle, success: 100, lookupMs: 240);

        var (result, _) = Run("f5-dns-slow", bundle);

        Assert.Equal((CandidateKind.Node, "dns"), (Assert.Single(result.Suspects).Kind, result.Suspects[0].Id));
    }

    [Fact]
    public void SlowLinkToDns_BlamesTheLinkBeforeDns()
    {
        var bundle = Quiet();
        Dns(bundle, success: 100, lookupMs: 240);
        Signal(bundle["links"]![2]!["probes"]![0]!["latency_ms"]!, 0.2, 240, 301);

        var (result, _) = Run("dns-link-slow", bundle);

        Assert.Equal(["L4", "dns"], result.Suspects.Select(s => s.Id));
        Assert.Equal(Layer.Network, result.Layer.Value);
        Assert.Equal(0.667, result.Suspects[0].Confidence);
    }

    [Theory]
    [InlineData("slow", 100, 240)]
    [InlineData("failing", 14, 690)]
    public void DnsTroubleWithoutPings_NamesTheServerAndItsLink(string name, double success, double lookupMs)
    {
        var bundle = Quiet();
        WithoutPings(bundle);
        Dns(bundle, success, lookupMs);
        Signal(bundle["nodes"]![5]!["container_up"]!, 1, 1, 1);

        var (result, _) = Run($"dns-{name}-no-pings", bundle);

        Assert.Equal(["L4", "dns"], result.Suspects.Select(s => s.Id));
        Assert.Equal([0.5, 0.5], result.Suspects.Select(s => s.Confidence));
        Assert.Contains("equally well", result.Summary, StringComparison.Ordinal);
        Assert.Equal("/links/2/probes", result.Suspects[0].Evidence[0].Pointer);
    }

    [Fact]
    public void StoppedDnsServerWithoutPings_BlamesDnsAlone()
    {
        var bundle = Quiet();
        WithoutPings(bundle);
        Dns(bundle, success: 12, lookupMs: 0.4);
        Signal(bundle["nodes"]![5]!["container_up"]!, 1, 0.165, 1);

        var (result, _) = Run("dns-stop-no-pings", bundle);

        Assert.Equal("dns", Assert.Single(result.Suspects).Id);
    }

    [Fact]
    public void DnsFailsBecauseItsLinkIsDown_BlamesTheLink()
    {
        var bundle = Quiet();
        Dns(bundle, success: 0, lookupMs: 0.4);
        Signal(bundle["links"]![2]!["probes"]![0]!["loss_pct"]!, 0, 90, 100);

        var (result, _) = Run("dns-link-down", bundle);

        Assert.Equal(["L4", "dns"], result.Suspects.Select(s => s.Id));
    }

    [Fact]
    public void Fault6_DatabaseOverload_BlamesTheDatabase_NotTheNetwork()
    {
        // As measured in the lab: a database without free CPU makes calls wait outside server_ms, not inside it.
        var bundle = Quiet();
        Calls(bundle, server: (0.424, 1.107), outside: (0.999, 191.761));
        Signal(bundle["nodes"]![4]!["cpu_pct"]!, 2.802, 40.403, 50.2);

        var (result, _) = Run("f6-db-overload", bundle);

        var top = Assert.Single(result.Suspects);
        Assert.Equal(("database", Layer.Database), (top.Id, top.Layer));
        Assert.Contains("no link on their path is out of its normal range", top.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Fault6_SlowQueries_TimeInsideTheDatabase_BlamesTheDatabase()
    {
        var bundle = Quiet();
        Calls(bundle, server: (1.2, 48.7), outside: (0.6, 2.1));

        var (result, _) = Run("f6-slow-queries", bundle);

        var top = Assert.Single(result.Suspects);
        Assert.Equal(("database", Layer.Database), (top.Id, top.Layer));
        Assert.Contains("inside the database", top.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Fault7_BusyCheckout_BlamesTheApplication_NotTheNetwork()
    {
        // The trap: outside_db_ms rises because it holds checkout's own driver time. Every link is normal.
        var bundle = Quiet();
        Calls(bundle, server: (1.2, 1.4), outside: (0.6, 72.5));
        Signal(bundle["nodes"]![3]!["cpu_pct"]!, 8.4, 46, 50.4);

        var (result, _) = Run("f7-cpu-checkout", bundle);

        var top = Assert.Single(result.Suspects);
        Assert.Equal(("checkout", Layer.Application), (top.Id, top.Layer));
        Assert.Contains("no link on their path is out of its normal range", top.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void SlowDbCallsAlone_NeverBlameALink()
    {
        var bundle = Quiet();
        Calls(bundle, server: (1.2, 1.3), outside: (0.6, 150));

        var (result, _) = Run("slow-calls-only", bundle);

        Assert.Equal(AnalysisStatus.InsufficientEvidence, result.Status);
        Assert.Empty(result.Suspects);
    }

    [Fact]
    public void SlowLinkAndBusyCheckout_TheSplitFavoursTheLinkOnTheDbPath()
    {
        var bundle = Quiet();
        Calls(bundle, server: (1.2, 1.3), outside: (0.6, 41));
        Signal(bundle["links"]![1]!["probes"]![0]!["latency_ms"]!, 0.4, 40.4, 41);
        Signal(bundle["nodes"]![3]!["cpu_pct"]!, 8.4, 60, 70);

        var (result, _) = Run("link-and-cpu", bundle);

        Assert.Equal(["L3", "checkout"], result.Suspects.Select(s => s.Id));
        Assert.Equal("/db_calls/outside_db_ms", result.Suspects[0].Evidence[^1].Pointer);
    }

    [Fact]
    public void NormalDbCalls_FavourTheLinkBetweenClientAndCheckout()
    {
        // L6 is only on checkout -> database, L7 only on client -> checkout. DB calls are normal, so L7 fits better.
        var bundle = Quiet();
        Signal(bundle["links"]![4]!["probes"]![0]!["latency_ms"]!, 0.4, 40.4, 41);
        Signal(bundle["links"]![5]!["probes"]![0]!["latency_ms"]!, 0.4, 40.4, 41);

        var (result, _) = Run("client-side-link", bundle);

        Assert.Equal(["L7", "L6"], result.Suspects.Select(s => s.Id));
    }

    [Fact]
    public void Fault8_BurstsOnL2_SeenByTheHighestSecond_Rank1L2()
    {
        var bundle = Quiet();
        var util = bundle["links"]![0]!["utilisation"]![0]!["util_pct"]!;
        Signal(util, 2.2, 14.8, 98.9);
        Signal(bundle["links"]![0]!["qdisc_drops_per_s"]!, 0, 6.3, 88);

        var (result, _) = Run("f8-microburst-l2", bundle);

        Assert.Equal("L2", Assert.Single(result.Suspects).Id);
    }

    [Fact]
    public void NoMeasuredSplit_NoLayerRule()
    {
        var bundle = Quiet();
        Calls(bundle, server: (1.2, 48.7), outside: (0.6, 2.1));
        foreach (var window in new[] { "baseline", "current" })
        {
            bundle["db_calls"]!["outside_db_ms"]![window] = new JsonObject
            {
                ["count"] = 0, ["error_count"] = 0, ["p50"] = null, ["p95"] = null, ["max"] = null,
            };
        }

        var (result, _) = Run("no-split", bundle);

        Assert.Equal(["/db_calls/server_ms"], Assert.Single(result.Suspects).Evidence.Select(e => e.Pointer));
    }
}
