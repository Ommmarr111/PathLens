using PathLens.Domain.Evidence;

namespace PathLens.Domain.Engine;

/// <summary>
/// The layer rules of the engine (BE-18; Phase 2 Baseline §4.5 step 2). They read which part of the service got slower and
/// favour the candidates that fit. A rule only favours a candidate that already has a finding: a slow service or slow DB
/// calls alone never blame a link (negative cases, faults 6 and 7).
/// </summary>
public static class LayerRules
{
    private static readonly FindingType[] LinkBroken = [FindingType.LinkDown, FindingType.Loss];

    public static IReadOnlyList<FavouredCandidate> Apply(EvidenceBundle bundle, IReadOnlyCollection<Finding> findings, RuleThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(bundle);
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(thresholds);

        var favoured = new List<FavouredCandidate>();
        DbCallRules(bundle, findings, thresholds, favoured);
        DnsRules(bundle, findings, favoured);
        return favoured;
    }

    private static void DbCallRules(EvidenceBundle bundle, IReadOnlyCollection<Finding> findings, RuleThresholds thresholds, List<FavouredCandidate> favoured)
    {
        var calls = bundle.DbCalls;
        // Unknown (no measured calls in a window) is not the same as normal: no rule may build on it.
        if (calls.OutsideDbMs is not { Baseline.P95: double before, Current.P95: double now })
        {
            return;
        }

        var outsideUp = now - before >= thresholds.OutsideDbDeltaMs;
        var measured = FormattableString.Invariant($"outside_db_ms p95 went from {before} ms to {now} ms");
        var serverUp = findings.Any(f => f.Type == FindingType.DbTime);

        if (outsideUp)
        {
            var links = LinksWithFinding(bundle, findings, calls.From, calls.To);
            favoured.AddRange(links.Select(link => new FavouredCandidate(CandidateKind.Link, link, "/db_calls/outside_db_ms",
                $"DB calls lost their time outside the database ({measured}), and {link} is on their path")));

            // server_ms counts only the time PostgreSQL works on a statement. A host without free CPU, on either end, also
            // makes the call wait, and that wait is in outside_db_ms (measured in the lab for faults 6 and 7).
            if (links.Count == 0)
            {
                favoured.AddRange(new[] { calls.From, calls.To }.Where(node => Has(findings, FindingType.Cpu, node)).Select(node =>
                    new FavouredCandidate(CandidateKind.Node, node, "/db_calls/outside_db_ms",
                        $"DB calls got slower ({measured}) while every link on their path is normal, so they wait for the busy {node} host")));
            }
        }
        else if (serverUp)
        {
            favoured.Add(new FavouredCandidate(CandidateKind.Node, calls.To, "/db_calls/outside_db_ms",
                $"DB calls got slower inside the database and not on the way to it ({measured})"));
        }
        else if (calls.ServerMs is { Baseline.P95: not null, Current.P95: not null })
        {
            var probe = bundle.ServiceProbes.HttpUptime;
            favoured.AddRange(LinksWithFinding(bundle, findings, probe.Source, probe.Target).Select(link =>
                new FavouredCandidate(CandidateKind.Link, link, "/service_probes/http_uptime/duration_ms",
                    $"The DB calls that were made took their normal time, and {link} is on the path from {probe.Source} to {probe.Target}")));
        }
    }

    private static void DnsRules(EvidenceBundle bundle, IReadOnlyCollection<Finding> findings, List<FavouredCandidate> favoured)
    {
        var dns = bundle.ServiceProbes.Dns.Target;
        var onCallPath = bundle.Paths.SelectMany(p => p.Links).ToHashSet();
        if (!(Has(findings, FindingType.DnsFailed, dns) || Has(findings, FindingType.DnsTime, dns))
            || findings.Any(f => f.Kind == CandidateKind.Link && onCallPath.Contains(f.Id)))
        {
            return;
        }

        // A link that is down or loses packets explains the DNS failure. Latency alone does not decide: a slow dns host
        // answers pings late too, so its link shows the same rise.
        var broken = bundle.Links
            .Where(l => l.Utilisation.Any(u => u.FromNode == dns || u.ToNode == dns))
            .Where(l => findings.Any(f => f.Kind == CandidateKind.Link && f.Id == l.LinkId && LinkBroken.Contains(f.Type)))
            .Select(l => l.LinkId)
            .ToList();
        favoured.AddRange(broken.Select(link => new FavouredCandidate(CandidateKind.Link, link, "/service_probes/dns",
            $"DNS lookups suffer, and {link} is the link to {dns}")));
        if (broken.Count == 0)
        {
            favoured.Add(new FavouredCandidate(CandidateKind.Node, dns, "/service_probes/dns",
                "DNS lookups suffer while every link on the call paths of the service is normal"));
        }
    }

    private static bool Has(IEnumerable<Finding> findings, FindingType type, string node) =>
        findings.Any(f => f.Type == type && f.Kind == CandidateKind.Node && f.Id == node);

    private static List<string> LinksWithFinding(EvidenceBundle bundle, IReadOnlyCollection<Finding> findings, string from, string to) =>
        bundle.Paths.Where(p => p.From == from && p.To == to)
            .SelectMany(p => p.Links)
            .Distinct()
            .Where(link => findings.Any(f => f.Kind == CandidateKind.Link && f.Id == link))
            .ToList();
}
