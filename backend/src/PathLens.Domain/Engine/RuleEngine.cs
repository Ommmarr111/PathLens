using System.Globalization;
using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Metrics;

namespace PathLens.Domain.Engine;

/// <summary>
/// The rule-based engine v1 (BE-16; Phase 2 Baseline §4.5): bundle in, result out. Pure: no I/O, no clock (the caller
/// gives <c>produced_at</c> and sets <c>duration_ms</c>), no logging, so the same bundle always gives the same result.
/// v1 covers the network faults (1 to 4: loss, delay, congestion, link down) and the node findings they need:
/// <list type="number">
/// <item>Findings: link probes (latency up, loss up, loss 100 % = down), utilisation, queue drops; node unreachable,
/// container down, CPU up; DB time up on the database node. Only <c>ok</c> Signals count.</item>
/// <item>Score: Σ weight × min(deviation ÷ threshold, cap) per candidate, × <c>OffPathFactor</c> when the candidate is on
/// no path. A router is a suspect only through a node finding, so network faults land on links.</item>
/// <item>Rank by score (on-path first on ties, then candidate order); confidence = score ÷ total, 3 decimals.</item>
/// <item>Refuse (<c>insufficient_evidence</c>) when nothing has a score, or when every link probe Signal is missing.</item>
/// </list>
/// The layer rules for faults 5 to 8 (DB-call split, negative cases) are BE-18.
/// </summary>
public static class RuleEngine
{
    public const string Name = "pathlens-rules";

    private const int MaxEvidence = 10;

    public static AnalysisResult Analyze(EvidenceBundle bundle, RuleOptions rules, DateTimeOffset producedAt)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(rules);

        var analyzer = new AnalyzerInfo(AnalyzerKind.Rules, Name, rules.Version, null);
        var probeSignals = bundle.Links.SelectMany(l => l.Probes).SelectMany(p => new[] { p.LatencyMs, p.LossPct }).ToList();
        if (probeSignals.Count > 0 && probeSignals.All(s => s.Status != ValueStatus.Ok))
        {
            return Refuse(bundle, analyzer, producedAt, "Every link probe value is missing, so the rule engine cannot tell where the problem is.");
        }

        var findings = Findings(bundle, rules);
        var onPath = bundle.Paths.SelectMany(p => p.Links.Select(l => (CandidateKind.Link, l)))
            .Concat(bundle.Paths.SelectMany(p => p.Hops.SelectMany(h => new[] { (CandidateKind.Node, h.FromNode), (CandidateKind.Node, h.ToNode) })))
            .ToHashSet();

        var scored = bundle.Candidates
            .Select((candidate, order) =>
            {
                var own = findings.Where(f => f.Kind == candidate.Kind && f.Id == candidate.Id).OrderByDescending(f => f.Score).ToList();
                var isOnPath = onPath.Contains((candidate.Kind, candidate.Id));
                var score = own.Sum(f => f.Score) * (isOnPath ? 1 : rules.OffPathFactor);
                return (Candidate: candidate, Findings: own, Score: score, OnPath: isOnPath, Order: order);
            })
            .Where(s => s.Score > 0)
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.OnPath)
            .ThenBy(s => s.Order)
            .ToList();

        if (scored.Count == 0)
        {
            return Refuse(bundle, analyzer, producedAt, "No link or node in the bundle is out of its normal range, so the rule engine names no suspect.");
        }

        var total = scored.Sum(s => s.Score);
        var suspects = scored.Take(AnalysisResult.MaxSuspects).Select((s, i) => new Suspect(
            i + 1,
            s.Candidate.Kind,
            s.Candidate.Id,
            s.Candidate.Layer,
            Rounding.Round3(s.Score / total),
            s.Findings.Take(MaxEvidence).Select(f => new EvidenceRef(f.Pointer, Cut(f.Observation, 300))).ToList(),
            Cut(Explanation(s.Candidate, s.Findings, s.OnPath), 500))).ToList();

        var top = suspects[0];
        var layerConfidence = Rounding.Round3(scored.Where(s => s.Candidate.Layer == top.Layer).Sum(s => s.Score) / total);
        var summary = $"{bundle.Incident.AffectedService} is {Symptom(bundle)}. The rule engine blames the {Text(top.Layer)} layer, "
                      + $"most likely {Text(top.Kind)} {top.Id}: {top.Evidence[0].Observation}.";

        return new AnalysisResult(
            AnalysisResult.CurrentSchemaVersion,
            bundle.BundleId,
            analyzer,
            producedAt,
            0,
            AnalysisStatus.Ok,
            new LayerVerdict(top.Layer, layerConfidence),
            suspects,
            Cut(summary, 1000));
    }

    private static List<Finding> Findings(EvidenceBundle bundle, RuleOptions rules)
    {
        var (t, w, cap) = (rules.Thresholds, rules.Weights, rules.DeviationCap);
        var findings = new List<Finding>();
        void Add(CandidateKind kind, string id, double weight, double ratio, string pointer, string observation) =>
            findings.Add(new Finding(kind, id, weight * Math.Min(ratio, cap), pointer, observation));

        for (var i = 0; i < bundle.Links.Count; i++)
        {
            var link = bundle.Links[i];
            for (var j = 0; j < link.Probes.Count; j++)
            {
                var probe = link.Probes[j];
                var (latency, loss) = (probe.LatencyMs, probe.LossPct);
                if (IsOk(latency) && latency.Current - latency.Baseline is double rise && rise >= t.LatencyDeltaMs)
                {
                    Add(CandidateKind.Link, link.LinkId, w.Latency, rise / t.LatencyDeltaMs, $"/links/{i}/probes/{j}/latency_ms",
                        $"RTT from {probe.SrcIf} to {probe.Dst} rose from {N(latency.Baseline)} ms to {N(latency.Current)} ms");
                }

                if (!IsOk(loss))
                {
                    continue;
                }

                if (loss.Max >= t.LinkDownLossPct)
                {
                    Add(CandidateKind.Link, link.LinkId, w.LinkDown, cap, $"/links/{i}/probes/{j}/loss_pct",
                        $"The probe from {probe.SrcIf} to {probe.Dst} lost {N(loss.Max)} % of packets at its worst: the link looks down");
                }
                else if (loss.Current - loss.Baseline is double more && more >= t.LossDeltaPct)
                {
                    Add(CandidateKind.Link, link.LinkId, w.Loss, more / t.LossDeltaPct, $"/links/{i}/probes/{j}/loss_pct",
                        $"Loss from {probe.SrcIf} to {probe.Dst} rose from {N(loss.Baseline)} % to {N(loss.Current)} %");
                }
            }

            for (var k = 0; k < link.Utilisation.Count; k++)
            {
                var direction = link.Utilisation[k];
                var util = direction.UtilPct;
                if (IsOk(util) && util.Max is double max && max >= t.UtilPct)
                {
                    Add(CandidateKind.Link, link.LinkId, w.Utilisation, max / t.UtilPct, $"/links/{i}/utilisation/{k}/util_pct",
                        $"Utilisation {direction.FromNode} -> {direction.ToNode} reached {N(max)} % (mean {N(util.Current)} %, before {N(util.Baseline)} %)");
                }
            }

            var drops = link.QdiscDropsPerS;
            if (IsOk(drops) && drops.Max - drops.Baseline is double extra && extra >= t.QdiscDropsPerS)
            {
                Add(CandidateKind.Link, link.LinkId, w.QdiscDrops, extra / t.QdiscDropsPerS, $"/links/{i}/qdisc_drops_per_s",
                    $"Queue drops at {link.MeasuredAt} reached {N(drops.Max)} per second (before {N(drops.Baseline)})");
            }
        }

        for (var i = 0; i < bundle.Nodes.Count; i++)
        {
            var node = bundle.Nodes[i];
            if (node.Reachability.Status == NodeHealthStatus.Unreachable)
            {
                Add(CandidateKind.Node, node.NodeId, w.Unreachable, 1, $"/nodes/{i}/reachability",
                    $"{node.NodeId} did not answer any probe when the bundle was built");
            }

            var up = node.ContainerUp;
            if (IsOk(up) && up.Current < 1)
            {
                Add(CandidateKind.Node, node.NodeId, w.NodeDown, cap * (1 - up.Current!.Value), $"/nodes/{i}/container_up",
                    $"The {node.NodeId} container was up for {N(up.Current * 100)} % of the incident window");
            }

            var cpu = node.CpuPct;
            if (IsOk(cpu) && cpu.Current - cpu.Baseline is double busier && busier >= t.CpuDeltaPct)
            {
                Add(CandidateKind.Node, node.NodeId, w.Cpu, busier / t.CpuDeltaPct, $"/nodes/{i}/cpu_pct",
                    $"CPU of {node.NodeId} rose from {N(cpu.Baseline)} % to {N(cpu.Current)} %");
            }
        }

        var server = bundle.DbCalls.ServerMs;
        if (server.Baseline.P95 is > 0 and double before && server.Current.P95 is double now && now / before >= t.ServerMsRatio
            && bundle.Nodes.Any(n => n.NodeId == bundle.DbCalls.To))
        {
            Add(CandidateKind.Node, bundle.DbCalls.To, w.DbTime, now / before / t.ServerMsRatio, "/db_calls/server_ms",
                $"Time inside the database (server_ms p95) rose from {N(before)} ms to {N(now)} ms");
        }

        return findings;
    }

    private static AnalysisResult Refuse(EvidenceBundle bundle, AnalyzerInfo analyzer, DateTimeOffset producedAt, string summary) => new(
        AnalysisResult.CurrentSchemaVersion,
        bundle.BundleId,
        analyzer,
        producedAt,
        0,
        AnalysisStatus.InsufficientEvidence,
        new LayerVerdict(null, 0),
        [],
        summary);

    private static string Explanation(Candidate candidate, List<Finding> findings, bool onPath)
    {
        var where = onPath ? "is on a call path of the service" : "is not on a call path of the service";
        var count = findings.Count == 1 ? "1 finding" : $"{findings.Count} findings";
        return $"{Text(candidate.Kind)} {candidate.Id} {where} and has {count}; the strongest: {findings[0].Observation}.";
    }

    private static string Symptom(EvidenceBundle bundle) => bundle.Incident.Symptom.Kind switch
    {
        Incidents.SymptomKind.Slow => "slow",
        Incidents.SymptomKind.Errors => "returning errors",
        _ => "unavailable",
    };

    private static bool IsOk(Signal signal) => signal.Status == ValueStatus.Ok && signal.Baseline is not null && signal.Current is not null;

    private static string N(double? value) => value is double v ? Rounding.Round3(v).ToString("0.###", CultureInfo.InvariantCulture) : "unknown";

    private static string Text(Layer layer) => layer.ToString().ToLowerInvariant();

    private static string Text(CandidateKind kind) => kind == CandidateKind.Link ? "link" : "node";

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
