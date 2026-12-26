using Microsoft.Extensions.Options;
using PathLens.Application.Abstractions;
using PathLens.Application.Common;
using PathLens.Application.Options;
using PathLens.Application.Topology;
using PathLens.Application.Traces;
using PathLens.Domain;
using PathLens.Domain.Evidence;
using PathLens.Domain.Metrics;
using PathLens.Domain.Topology;
using PathLens.Domain.Traces;

namespace PathLens.Application.Evidence;

/// <summary>
/// Builds the evidence bundle of one incident (BE-15; Phase 2 Baseline §4.4; <c>contracts/ai/evidence-bundle.schema.json</c>).
/// <list type="bullet">
/// <item>Windows: incident = [<c>opened_at</c> − <c>IncidentLeadSeconds</c>, build time]; baseline = <c>BaselineSeconds</c>
/// ending <c>BaselineGapSeconds</c> before the incident window, or shorter or earlier when an earlier incident is that
/// close (<see cref="BaselineWindow"/>, D-093).</item>
/// <item>Paths: client → the service's node, then the service's node → its database (<see cref="Monitoring"/>).</item>
/// <item>Candidates: every link and node on the paths and on the way to the dns node, except the client.</item>
/// <item>Signals: Prometheus means and max over each window; health and reachability: the map colours at build time.</item>
/// <item><c>db_calls</c>: the Phase 1 trace records of each window, from the service's node to the database.</item>
/// <item><c>data_quality</c>: a JSON Pointer for every Signal that is not <c>ok</c>, and a note saying why.</item>
/// </list>
/// The builder reads only; storing the bundle is <see cref="IEvidenceRepository"/>. Prometheus, Tempo or the database
/// failing is an exception, as in Phase 1.
/// </summary>
public sealed class EvidenceBuilder(
    ITopologyRepository repository,
    IIncidentRepository incidents,
    IPathFinder pathFinder,
    TopologyHealthService health,
    IWindowMetricsReader metrics,
    TraceRecordService traces,
    IServerTimeSource serverTimeSource,
    IOptions<EvidenceOptions> evidenceOptions,
    TimeProvider timeProvider)
{
    /// <summary>The bundle needs a DNS target even when the network has no resolver.</summary>
    private const string NoDns = "none";

    private static readonly string[] HttpProbe = ["uptime_success_pct", "uptime_duration_ms"];
    private static readonly string[] DnsProbe = ["dns_success_pct", "dns_lookup_ms"];
    private static readonly string[] Canonicals = ["tx_bps", "rx_bps", "loss_pct", "latency_ms", "qdisc_drops", "cpu_pct", "mem", .. HttpProbe, .. DnsProbe];

    public async Task<Result<EvidenceBundle>> BuildAsync(BundleIncident incident, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(incident);
        var options = evidenceOptions.Value;
        var createdAt = timeProvider.GetUtcNow();

        var incidentWindow = new TimeWindow(incident.OpenedAt.AddSeconds(-options.IncidentLeadSeconds), createdAt);
        if (incidentWindow.End <= incidentWindow.Start)
        {
            return Error.Validation(new Dictionary<string, string[]> { ["opened_at"] = ["must be before the build time"] });
        }

        if (await repository.GetMetaAsync(cancellationToken) is not { } meta)
        {
            return CommonErrors.TopologyNotLoaded;
        }

        var topology = await repository.GetTopologyAsync(cancellationToken);
        if (topology.Monitoring is not { } watched || watched.Service != incident.AffectedService)
        {
            return Error.Validation(new Dictionary<string, string[]>
            {
                ["affected_service"] = [$"'{incident.AffectedService}' is not the watched service of the topology"],
            });
        }

        var notes = new List<string>();
        var windows = new BundleWindows(await BaselineAsync(incident, incidentWindow, notes, cancellationToken), incidentWindow);

        // Paths of the service's calls: client → service, service → database.
        var paths = new List<NetworkPath>();
        foreach (var (from, to) in new[] { (watched.ClientNode, watched.ServiceNode), (watched.ServiceNode, watched.DatabaseNode) })
        {
            if (to is null)
            {
                continue;
            }

            var hops = await pathFinder.FindPathAsync(from, to, cancellationToken);
            if (hops.Count == 0)
            {
                return new Error(ErrorCodes.NoPath, "No path", $"There is no path from '{from}' to '{to}'.");
            }

            paths.Add(new NetworkPath(from, to, hops));
        }

        // The way of the DNS lookups is not a call path (the engine weighs it differently), but every link and router on it
        // can be the cause.
        var toDns = watched.DnsNode is null ? [] : await pathFinder.FindPathAsync(watched.ServiceNode, watched.DnsNode, cancellationToken);

        // Candidates, in topology order (routers first, then hosts; links by number).
        var allHops = paths.SelectMany(p => p.Hops).Concat(toDns).ToList();
        var nodeIds = allHops.SelectMany(h => new[] { h.FromNode, h.ToNode }).Where(id => id != watched.ClientNode).ToHashSet(StringComparer.Ordinal);
        var linkIds = allHops.Select(h => h.LinkId).ToHashSet(StringComparer.Ordinal);
        var nodes = topology.Nodes.Where(n => nodeIds.Contains(n.Id)).ToList();
        var links = topology.Links.Where(l => linkIds.Contains(l.Id)).ToList();
        var candidates = links.Select(l => new Candidate(CandidateKind.Link, l.Id, Layer.Network))
            .Concat(nodes.Select(n => new Candidate(CandidateKind.Node, n.Id, LayerOf(n.Id, watched))))
            .ToList();

        // Map colours at build time, then aliases (both use the database, so one at a time).
        var healthResult = await health.GetHealthAsync(cancellationToken);
        if (!healthResult.IsSuccess)
        {
            return healthResult.Error;
        }

        var aliases = await repository.GetAliasesAsync(nodes.Select(n => n.Id).ToList(), cancellationToken);

        // Prometheus targets, as in /api/links/metrics: the a-end interface, the a-end probe and, when the b end is a
        // router, the reverse probe. CPU and memory: every alias of the node as the container name.
        var routers = topology.Nodes.Where(n => n.Type == NodeType.Router).Select(n => n.Id).ToHashSet(StringComparer.Ordinal);
        var interfaces = links.Select(l => Target(("node", l.ANodeId), ("device", Ifname(l.AInterfaceId)))).ToList();
        var probes = links
            .SelectMany(l => routers.Contains(l.BNodeId)
                ? new[] { (Link: l, SrcIf: l.AInterfaceId, Dst: l.BNodeId), (Link: l, SrcIf: l.BInterfaceId, Dst: l.ANodeId) }
                : new[] { (Link: l, SrcIf: l.AInterfaceId, Dst: l.BNodeId) })
            .ToList();
        var probeTargets = probes.Select(p => Target(("src_if", p.SrcIf), ("dst", p.Dst))).ToList();
        var containers = nodes
            .SelectMany(n => aliases.GetValueOrDefault(n.Id, []).Select(alias => (Node: n.Id, Alias: alias)))
            .ToList();
        var containerTargets = containers.Select(c => Target(("name", c.Alias))).ToList();

        // The service probes: HTTP from the client to the service (NW-10), DNS to the resolver (NW-11).
        // A network without a resolver has no DNS probe: nothing is read, and both values are not_available.
        var dnsTarget = watched.DnsNode ?? NoDns;
        var canonicals = watched.DnsNode is null ? Canonicals.Except(DnsProbe).ToList() : [.. Canonicals];

        IReadOnlyList<IReadOnlyDictionary<string, string>> TargetsOf(string canonical) => canonical switch
        {
            _ when HttpProbe.Contains(canonical) => [Target(("dst", incident.AffectedService))],
            _ when DnsProbe.Contains(canonical) => [Target(("dst", dnsTarget))],
            "loss_pct" or "latency_ms" => probeTargets,
            "cpu_pct" or "mem" => containerTargets,
            _ => interfaces,
        };

        var reads = canonicals.ToDictionary(
            c => c,
            c => (
                Baseline: metrics.ReadWindowAsync(c, TargetsOf(c), windows.Baseline.Start, windows.Baseline.End, cancellationToken),
                Current: metrics.ReadWindowAsync(c, TargetsOf(c), windows.Incident.Start, windows.Incident.End, cancellationToken)),
            StringComparer.Ordinal);

        // Trace records while Prometheus answers (the database is used by one call at a time).
        var maxTraces = options.MaxTracesPerWindow;
        var baselineRecords = await traces.ReadWindowAsync(watched, windows.Baseline.Start, windows.Baseline.End, maxTraces, cancellationToken);
        var incidentRecords = await traces.ReadWindowAsync(watched, windows.Incident.Start, windows.Incident.End, maxTraces, cancellationToken);

        await Task.WhenAll(reads.Values.SelectMany(r => new[] { r.Baseline, r.Current }));
        var read = reads.ToDictionary(r => r.Key, r => (Baseline: r.Value.Baseline.Result, Current: r.Value.Current.Result), StringComparer.Ordinal);

        var linkEvidence = links.Select((link, i) =>
        {
            var linkHealth = healthResult.Value.Links.First(h => h.LinkId == link.Id);
            return new LinkEvidence(
                link.Id,
                link.CapacityMbps,
                link.AInterfaceId,
                new LinkHealthSummary(linkHealth.Status, linkHealth.Reasons),
                [
                    new DirectionEvidence(link.ANodeId, link.BNodeId, SignalAt(read["tx_bps"], i, bps => Util(bps, link.CapacityMbps))),
                    new DirectionEvidence(link.BNodeId, link.ANodeId, SignalAt(read["rx_bps"], i, bps => Util(bps, link.CapacityMbps))),
                ],
                probes
                    .Select((p, j) => (p, j))
                    .Where(x => x.p.Link.Id == link.Id)
                    .Select(x => new ProbeEvidence(x.p.SrcIf, x.p.Dst, SignalAt(read["loss_pct"], x.j), SignalAt(read["latency_ms"], x.j)))
                    .ToList(),
                SignalAt(read["qdisc_drops"], i));
        }).ToList();

        var noContainer = new List<string>();
        var nodeEvidence = nodes.Select(node =>
        {
            var reach = healthResult.Value.Nodes.First(h => h.NodeId == node.Id);
            var (cpu, mem, up) = ContainerSignals(node.Id, containers, read["cpu_pct"], read["mem"]);
            if (cpu.Status == ValueStatus.NoData && up.Status == ValueStatus.NoData)
            {
                noContainer.Add(node.Id);
            }

            return new NodeEvidence(node.Id, node.Type, node.Services, new Reachability(reach.Status, reach.Reasons), cpu, mem, up);
        }).ToList();

        var serviceProbes = new ServiceProbes(
            new HttpUptimeEvidence(watched.ClientNode, incident.AffectedService, SignalAt(read["uptime_success_pct"], 0), SignalAt(read["uptime_duration_ms"], 0)),
            watched.DnsNode is null
                ? new DnsEvidence(dnsTarget, Signal.NotAvailable, Signal.NotAvailable)
                : new DnsEvidence(dnsTarget, SignalAt(read["dns_success_pct"], 0), SignalAt(read["dns_lookup_ms"], 0)));
        if (serviceProbes.HttpUptime.SuccessPct.Status == ValueStatus.NoData)
        {
            notes.Add("The HTTP uptime probe has no samples in the baseline or the incident window.");
        }

        if (serviceProbes.Dns.SuccessPct.Status == ValueStatus.NoData)
        {
            notes.Add("The DNS probe has no samples in the baseline or the incident window.");
        }

        if (watched.DnsNode is null)
        {
            notes.Add("The topology names no dns node, so there is no DNS probe.");
        }

        foreach (var canonical in canonicals.Where(c => !read[c].Current.Available))
        {
            notes.Add($"The metric catalogue has no PromQL for {canonical}, so its values are not_available.");
        }

        if (noContainer.Count > 0)
        {
            notes.Add($"No cAdvisor series has a container name equal to an alias of {string.Join(", ", noContainer)}, so their cpu_pct and container_up are no_data.");
        }

        var dbCalls = DbCallsOf(watched.ServiceNode, watched.DatabaseNode ?? watched.ServiceNode, baselineRecords, incidentRecords, maxTraces, notes);

        var bundle = new EvidenceBundle(
            EvidenceBundle.CurrentSchemaVersion,
            $"{incident.IncidentId}-b1",
            createdAt,
            incident,
            windows,
            new BundleTopology(meta.VersionLabel),
            paths,
            candidates,
            linkEvidence,
            nodeEvidence,
            serviceProbes,
            dbCalls,
            new DataQuality([], notes));

        return bundle with { DataQuality = new DataQuality(MissingPointers(bundle), notes) };
    }

    /// <summary>The usual baseline window, or free time next to it when an earlier incident touches it, with a note that says so.</summary>
    private async Task<TimeWindow> BaselineAsync(
        BundleIncident incident, TimeWindow incidentWindow, List<string> notes, CancellationToken cancellationToken)
    {
        var options = evidenceOptions.Value;
        var gap = TimeSpan.FromSeconds(options.BaselineGapSeconds);
        var shortest = TimeSpan.FromSeconds(Math.Min(options.BaselineMinSeconds, options.BaselineSeconds));
        var end = incidentWindow.Start - gap;
        var usual = new TimeWindow(end.AddSeconds(-options.BaselineSeconds), end);
        var earliest = usual.Start.AddSeconds(-options.BaselineLookbackSeconds);

        var earlier = await incidents.ListEarlierAsync(incident.AffectedService, earliest - gap, incident.OpenedAt, cancellationToken);
        var busy = earlier.Select(i => new TimeWindow(
            i.OpenedAt.AddSeconds(-options.IncidentLeadSeconds) - gap, (i.ResolvedAt ?? incident.OpenedAt) + gap));
        var chosen = BaselineWindow.Choose(usual, busy, shortest, earliest);
        if (chosen == usual)
        {
            return usual;
        }

        if (chosen is not null)
        {
            // Free of incidents can also mean that nothing ran yet. The probe that the detector uses tells; half of the
            // shortest window is enough, because single samples can be missing.
            var probe = await metrics.ReadWindowAsync(
                "uptime_success_pct", [Target(("dst", incident.AffectedService))], chosen.Start, chosen.End, cancellationToken);
            if (probe.Readings[0].PresentShare * (chosen.End - chosen.Start) >= shortest / 2)
            {
                notes.Add("An earlier incident is close, so the baseline window is not the usual one: it covers only time without an incident.");
                return chosen;
            }
        }

        notes.Add("The baseline window touches an earlier incident and there is no other measured time without one, so a part that was already broken then can look normal.");
        return usual;
    }

    private DbCalls DbCallsOf(
        string from, string to, TraceRecordWindow baseline, TraceRecordWindow current, int maxTraces, List<string> notes)
    {
        static List<ObservedTraceRecord> Calls(TraceRecordWindow window, string from, string to) =>
            window.Records.Where(r => r.Record.From == from && r.Record.To == to).ToList();

        var (b, c) = (Calls(baseline, from, to), Calls(current, from, to));

        static Stats Client(List<ObservedTraceRecord> records) =>
            Stats.Of(records.Select(r => (r.Record.ClientMs, r.IsError)).ToList());

        static Stats Server(List<ObservedTraceRecord> records) => Stats.Of(records
            .Where(r => r.Record.ServerMsStatus is ServerMsStatus.Measured or ServerMsStatus.Estimated && r.Record.ServerMs is not null)
            .Select(r => (r.Record.ServerMs!.Value, r.IsError))
            .ToList());

        static Stats Outside(List<ObservedTraceRecord> records) => Stats.Of(records
            .Where(r => r.Record.ServerMsStatus == ServerMsStatus.Measured && r.Record.OutsideDbMs is not null)
            .Select(r => (r.Record.OutsideDbMs!.Value, r.IsError))
            .ToList());

        int Count(ServerMsStatus status) => c.Count(r => r.Record.ServerMsStatus == status);

        var source = serverTimeSource.Source;
        if (source == ServerMsSource.Estimated)
        {
            notes.Add("server_ms is estimated (C), so outside_db_ms is not available.");
        }

        foreach (var (name, window) in new[] { ("baseline", baseline), ("incident", current) })
        {
            if (window.Truncated)
            {
                notes.Add($"Only {maxTraces} traces of the {name} window were read, so db_calls is a sample of that window.");
            }

            if (window.Skipped.InvalidSpan + window.Skipped.UnresolvedPeer > 0)
            {
                notes.Add($"In the {name} window {window.Skipped.InvalidSpan} invalid DB spans and {window.Skipped.UnresolvedPeer} with an unknown peer were skipped.");
            }
        }

        return new DbCalls(
            from,
            to,
            source,
            new StatusCounts(
                Count(ServerMsStatus.Measured),
                Count(ServerMsStatus.Estimated),
                Count(ServerMsStatus.Unmatched),
                Count(ServerMsStatus.Ambiguous),
                Count(ServerMsStatus.OutOfBounds),
                Count(ServerMsStatus.SourceUnavailable)),
            new Distribution(Client(b), Client(c)),
            new Distribution(Server(b), Server(c)),
            new Distribution(Outside(b), Outside(c)),
            c.Select(r => r.Record)
                .OrderByDescending(r => r.ClientMs)
                .ThenBy(r => r.SpanId, StringComparer.Ordinal)
                .Take(DbCalls.MaxSamples)
                .ToList());
    }

    /// <summary>
    /// CPU, memory and container-up of one node. The node's container is the first alias that had a CPU series in either
    /// window; memory uses the same alias. container_up: the share of each window the CPU series was there.
    /// </summary>
    private static (Signal Cpu, Signal Mem, Signal Up) ContainerSignals(
        string nodeId,
        List<(string Node, string Alias)> containers,
        (WindowReadResult Baseline, WindowReadResult Current) cpu,
        (WindowReadResult Baseline, WindowReadResult Current) mem)
    {
        if (!cpu.Current.Available)
        {
            return (Signal.NotAvailable, mem.Current.Available ? Signal.NoData : Signal.NotAvailable, Signal.NotAvailable);
        }

        var index = containers
            .Select((c, i) => (c, i))
            .Where(x => x.c.Node == nodeId && (cpu.Baseline.Readings[x.i].PresentShare > 0 || cpu.Current.Readings[x.i].PresentShare > 0))
            .Select(x => (int?)x.i)
            .FirstOrDefault();
        if (index is not int i)
        {
            return (Signal.NoData, mem.Current.Available ? Signal.NoData : Signal.NotAvailable, Signal.NoData);
        }

        var (baseShare, currentShare) = (cpu.Baseline.Readings[i].PresentShare, cpu.Current.Readings[i].PresentShare);
        var up = new Signal(Rounding.Round3(baseShare), Rounding.Round3(currentShare), currentShare > 0 ? 1 : 0, ValueStatus.Ok);
        return (SignalAt(cpu, i), SignalAt(mem, i), up);
    }

    /// <summary>Baseline mean, incident mean and incident max of one target, optionally converted (bps → util_pct).</summary>
    private static Signal SignalAt(
        (WindowReadResult Baseline, WindowReadResult Current) read, int index, Func<double?, double?>? convert = null)
    {
        if (!read.Current.Available)
        {
            return Signal.NotAvailable;
        }

        convert ??= v => v;
        var (baseline, current) = (read.Baseline.Readings[index], read.Current.Readings[index]);
        return Signal.Of(convert(baseline.Mean), convert(current.Mean), convert(current.Max));
    }

    private static double? Util(double? bps, int capacityMbps) => UtilisationCalculator.Calculate(bps, capacityMbps).UtilPct;

    /// <summary>JSON Pointers (RFC 6901) to every Signal whose status is not ok.</summary>
    private static List<string> MissingPointers(EvidenceBundle bundle)
    {
        var missing = new List<string>();
        void Check(string pointer, Signal signal)
        {
            if (signal.Status != ValueStatus.Ok)
            {
                missing.Add(pointer);
            }
        }

        for (var i = 0; i < bundle.Links.Count; i++)
        {
            var link = bundle.Links[i];
            for (var j = 0; j < link.Utilisation.Count; j++)
            {
                Check($"/links/{i}/utilisation/{j}/util_pct", link.Utilisation[j].UtilPct);
            }

            for (var j = 0; j < link.Probes.Count; j++)
            {
                Check($"/links/{i}/probes/{j}/loss_pct", link.Probes[j].LossPct);
                Check($"/links/{i}/probes/{j}/latency_ms", link.Probes[j].LatencyMs);
            }

            Check($"/links/{i}/qdisc_drops_per_s", link.QdiscDropsPerS);
        }

        for (var i = 0; i < bundle.Nodes.Count; i++)
        {
            Check($"/nodes/{i}/cpu_pct", bundle.Nodes[i].CpuPct);
            Check($"/nodes/{i}/mem_bytes", bundle.Nodes[i].MemBytes);
            Check($"/nodes/{i}/container_up", bundle.Nodes[i].ContainerUp);
        }

        Check("/service_probes/http_uptime/success_pct", bundle.ServiceProbes.HttpUptime.SuccessPct);
        Check("/service_probes/http_uptime/duration_ms", bundle.ServiceProbes.HttpUptime.DurationMs);
        Check("/service_probes/dns/success_pct", bundle.ServiceProbes.Dns.SuccessPct);
        Check("/service_probes/dns/lookup_ms", bundle.ServiceProbes.Dns.LookupMs);
        return missing;
    }

    /// <summary>Every other node on a path is a router: only routers are transit nodes.</summary>
    private static Layer LayerOf(string nodeId, Monitoring watched) =>
        nodeId == watched.ServiceNode ? Layer.Application
        : nodeId == watched.DatabaseNode ? Layer.Database
        : nodeId == watched.DnsNode ? Layer.Dns
        : Layer.Network;

    private static string Ifname(string interfaceId) => interfaceId[(interfaceId.IndexOf(':') + 1)..];

    private static IReadOnlyDictionary<string, string> Target(params (string Role, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Role, p => p.Value, StringComparer.Ordinal);
}
