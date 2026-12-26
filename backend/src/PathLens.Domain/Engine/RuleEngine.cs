using System.Globalization;
using PathLens.Domain.Analysis;
using PathLens.Domain.Evidence;
using PathLens.Domain.Metrics;

namespace PathLens.Domain.Engine;

/// <summary>
/// The rule-based engine (BE-16, BE-18; Phase 2 Baseline §4.5): bundle in, result out. Pure: no I/O, no clock (the caller
/// gives <c>produced_at</c> and sets <c>duration_ms</c>), no logging, so the same bundle always gives the same result.
/// Its steps:
/// <list type="number">
/// <item>Findings: link probes (latency up, loss up, loss 100 % = down), utilisation, queue drops; node unreachable,
/// container down, CPU up; DB time up on the database node; DNS lookups slow or failing on the dns node. Only <c>ok</c> Signals count.</item>
/// <item>Score: Σ weight × min(deviation ÷ threshold, cap) per candidate, × <c>OffPathFactor</c> when the candidate is on
/// no path, × <c>LayerFactor</c> when <see cref="LayerRules"/> favour it. Two parts that the evidence cannot tell apart get the same score. A router is a suspect only through a node finding, so network faults land on links.</item>
/// <item>Rank by score (on-path first on ties, then candidate order); confidence = score ÷ total, 3 decimals.</item>
/// <item>Refuse (<c>insufficient_evidence</c>) when nothing has a score. Without any link probe the other Signals still count (D-089).</item>
/// </list>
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
        var noProbes = bundle.Links.SelectMany(l => l.Probes).All(p => p.LatencyMs.Status != ValueStatus.Ok && p.LossPct.Current is null);

        var findings = Findings(bundle, rules);
        var favoured = LayerRules.Apply(bundle, findings, rules.Thresholds);
        if (LayerRules.LinkLikeDns(bundle, findings) is { } link)
        {
            findings.Add(link);
        }

        var onPath = bundle.Paths.SelectMany(p => p.Links.Select(l => (CandidateKind.Link, l)))
            .Concat(bundle.Paths.SelectMany(p => p.Hops.SelectMany(h => new[] { (CandidateKind.Node, h.FromNode), (CandidateKind.Node, h.ToNode) })))
            .ToHashSet();

        var scored = bundle.Candidates
            .Select((candidate, order) =>
            {
                var own = findings.Where(f => f.Kind == candidate.Kind && f.Id == candidate.Id).OrderByDescending(f => f.Score).ToList();
                var isOnPath = onPath.Contains((candidate.Kind, candidate.Id));
                var rule = favoured.FirstOrDefault(f => f.Kind == candidate.Kind && f.Id == candidate.Id);
                var score = own.Sum(f => f.Score) * (isOnPath ? 1 : rules.OffPathFactor) * (rule is null ? 1 : rules.LayerFactor);
                return (Candidate: candidate, Findings: own, Rule: rule, Score: score, OnPath: isOnPath, Order: order);
            })
            .Where(s => s.Score > 0)
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.OnPath)
            .ThenBy(s => s.Order)
            .ToList();

        if (scored.Count == 0)
        {
            return Refuse(bundle, analyzer, producedAt, noProbes
                ? "Every link probe value is missing and nothing else is out of its normal range, so the rule engine cannot tell where the problem is."
                : "No link or node in the bundle is out of its normal range, so the rule engine names no suspect.");
        }

        var total = scored.Sum(s => s.Score);
        var suspects = scored.Take(AnalysisResult.MaxSuspects).Select((s, i) => new Suspect(
            i + 1,
            s.Candidate.Kind,
            s.Candidate.Id,
            s.Candidate.Layer,
            Rounding.Round3(s.Score / total),
            Evidence(s.Findings, s.Rule),
            Cut(Explanation(s.Candidate, s.Findings, s.Rule, s.OnPath), 500))).ToList();

        var top = suspects[0];
        var layerConfidence = Rounding.Round3(scored.Where(s => s.Candidate.Layer == top.Layer).Sum(s => s.Score) / total);
        // Equal confidence means that the evidence fits both parts (D-089).
        var summary = $"{bundle.Incident.AffectedService} is {Symptom(bundle)}. "
                      + (suspects.Count > 1 && suspects[1].Confidence == top.Confidence
                          ? $"The evidence fits {Text(top.Kind)} {top.Id} and {Text(suspects[1].Kind)} {suspects[1].Id} equally well: "
                            + $"{top.Evidence[0].Observation}; {suspects[1].Evidence[0].Observation}."
                          : $"The rule engine blames the {Text(top.Layer)} layer, most likely {Text(top.Kind)} {top.Id}: {top.Evidence[0].Observation}.")
                      + (noProbes ? " No link probe was measured, so a slow or broken link can stay unseen." : "");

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
        void Add(FindingType type, CandidateKind kind, string id, double weight, double ratio, string pointer, string observation) =>
            findings.Add(new Finding(type, kind, id, weight * Math.Min(ratio, cap), pointer, observation));

        for (var i = 0; i < bundle.Links.Count; i++)
        {
            var link = bundle.Links[i];
            for (var j = 0; j < link.Probes.Count; j++)
            {
                var probe = link.Probes[j];
                var (latency, loss) = (probe.LatencyMs, probe.LossPct);
                var limit = Math.Max(t.LatencyDeltaMs, t.LatencyDeltaRatio * latency.Baseline ?? 0);
                if (IsOk(latency) && latency.Current - latency.Baseline is double rise && rise >= limit)
                {
                    Add(FindingType.Latency, CandidateKind.Link, link.LinkId, w.Latency, rise / limit, $"/links/{i}/probes/{j}/latency_ms",
                        $"RTT from {probe.SrcIf} to {probe.Dst} rose from {N(latency.Baseline)} ms to {N(latency.Current)} ms");
                }

                // A link that works loses nothing, so without a value from before the loss counts from zero (D-093).
                if (loss.Current is not double lost)
                {
                    continue;
                }

                if (loss.Max >= t.LinkDownLossPct)
                {
                    Add(FindingType.LinkDown, CandidateKind.Link, link.LinkId, w.LinkDown, cap, $"/links/{i}/probes/{j}/loss_pct",
                        $"The probe from {probe.SrcIf} to {probe.Dst} lost {N(loss.Max)} % of packets at its worst: the link looks down");
                }
                else if (lost - (loss.Baseline ?? 0) is var more && more >= t.LossDeltaPct)
                {
                    Add(FindingType.Loss, CandidateKind.Link, link.LinkId, w.Loss, more / t.LossDeltaPct, $"/links/{i}/probes/{j}/loss_pct",
                        loss.Baseline is null
                            ? $"The probe from {probe.SrcIf} to {probe.Dst} lost {N(lost)} % of packets, and no value from before the incident is known"
                            : $"Loss from {probe.SrcIf} to {probe.Dst} rose from {N(loss.Baseline)} % to {N(lost)} %");
                }
            }

            for (var k = 0; k < link.Utilisation.Count; k++)
            {
                var direction = link.Utilisation[k];
                var util = direction.UtilPct;
                if (IsOk(util) && util.Max is double max && max >= t.UtilPct)
                {
                    Add(FindingType.Utilisation, CandidateKind.Link, link.LinkId, w.Utilisation, max / t.UtilPct, $"/links/{i}/utilisation/{k}/util_pct",
                        $"Utilisation {direction.FromNode} -> {direction.ToNode} reached {N(max)} % (mean {N(util.Current)} %, before {N(util.Baseline)} %)");
                }
            }

            var drops = link.QdiscDropsPerS;
            if (IsOk(drops) && drops.Max - drops.Baseline is double extra && extra >= t.QdiscDropsPerS)
            {
                Add(FindingType.QdiscDrops, CandidateKind.Link, link.LinkId, w.QdiscDrops, extra / t.QdiscDropsPerS, $"/links/{i}/qdisc_drops_per_s",
                    $"Queue drops at {link.MeasuredAt} reached {N(drops.Max)} per second (before {N(drops.Baseline)})");
            }
        }

        for (var i = 0; i < bundle.Nodes.Count; i++)
        {
            var node = bundle.Nodes[i];
            if (node.Reachability.Status == NodeHealthStatus.Unreachable)
            {
                Add(FindingType.Unreachable, CandidateKind.Node, node.NodeId, w.Unreachable, 1, $"/nodes/{i}/reachability",
                    $"{node.NodeId} did not answer any probe when the bundle was built");
            }

            var up = node.ContainerUp;
            if (IsOk(up) && up.Current < 1)
            {
                Add(FindingType.NodeDown, CandidateKind.Node, node.NodeId, w.NodeDown, cap * (1 - up.Current!.Value), $"/nodes/{i}/container_up",
                    $"The {node.NodeId} container was up for {N(up.Current * 100)} % of the incident window");
            }

            var cpu = node.CpuPct;
            if (IsOk(cpu) && cpu.Current - cpu.Baseline is double busier && busier >= t.CpuDeltaPct)
            {
                Add(FindingType.Cpu, CandidateKind.Node, node.NodeId, w.Cpu, busier / t.CpuDeltaPct, $"/nodes/{i}/cpu_pct",
                    $"CPU of {node.NodeId} rose from {N(cpu.Baseline)} % to {N(cpu.Current)} %");
            }
        }

        // Calls that lost more time outside the database than inside it do not point at the database.
        var (server, outside) = (bundle.DbCalls.ServerMs, bundle.DbCalls.OutsideDbMs);
        var lostOutside = outside.Current.P95 - outside.Baseline.P95 ?? 0;
        if (server.Baseline.P95 is > 0 and double before && server.Current.P95 is double now && now / before >= t.ServerMsRatio
            && now - before >= lostOutside
            && bundle.Nodes.Any(n => n.NodeId == bundle.DbCalls.To))
        {
            Add(FindingType.DbTime, CandidateKind.Node, bundle.DbCalls.To, w.DbTime, now / before / t.ServerMsRatio, "/db_calls/server_ms",
                $"Time inside the database (server_ms p95) rose from {N(before)} ms to {N(now)} ms");
        }

        var dns = bundle.ServiceProbes.Dns;
        if (bundle.Nodes.Any(n => n.NodeId == dns.Target))
        {
            var answered = dns.SuccessPct;
            if (IsOk(answered) && answered.Current < answered.Baseline)
            {
                Add(FindingType.DnsFailed, CandidateKind.Node, dns.Target, w.DnsFailed, cap * (1 - answered.Current!.Value / 100),
                    "/service_probes/dns/success_pct", $"DNS lookups that got an answer fell from {N(answered.Baseline)} % to {N(answered.Current)} %");
            }

            var lookup = dns.LookupMs;
            if (IsOk(lookup) && lookup.Current - lookup.Baseline is double slower && slower >= t.DnsDeltaMs)
            {
                Add(FindingType.DnsTime, CandidateKind.Node, dns.Target, w.DnsTime, slower / t.DnsDeltaMs, "/service_probes/dns/lookup_ms",
                    $"A DNS lookup took {N(lookup.Current)} ms, before {N(lookup.Baseline)} ms");
            }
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

    /// <summary>The findings, strongest first, then the value a layer rule used; at most <see cref="MaxEvidence"/>.</summary>
    private static List<EvidenceRef> Evidence(List<Finding> findings, FavouredCandidate? rule)
    {
        var evidence = findings.Take(rule is null ? MaxEvidence : MaxEvidence - 1)
            .Select(f => new EvidenceRef(f.Pointer, Cut(f.Observation, 300)))
            .ToList();
        if (rule is not null)
        {
            evidence.Add(new EvidenceRef(rule.Pointer, Cut(rule.Reason, 300)));
        }

        return evidence;
    }

    private static string Explanation(Candidate candidate, List<Finding> findings, FavouredCandidate? rule, bool onPath)
    {
        var where = onPath ? "is on a call path of the service" : "is not on a call path of the service";
        var count = findings.Count == 1 ? "1 finding" : $"{findings.Count} findings";
        return $"{Text(candidate.Kind)} {candidate.Id} {where} and has {count}; the strongest: {findings[0].Observation}."
               + (rule is null ? "" : $" {rule.Reason}.");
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
