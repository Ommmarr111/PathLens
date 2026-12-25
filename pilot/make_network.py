"""Draws the pilot network and its fault list, and writes the lab files for it.

Usage, from the repository root:  python3 pilot/make_network.py

Nobody picks the network: seeds 1, 2, 3 ... are tried, and the first one that meets every condition in
`draw` is used. The fault list comes from the same seed. Everything that is not about the network (images,
commands, limits, scrape times) is copied from the files of v6.

This is the tool of one pilot, not the lab generator of the full study. It replaces the v6 files on this
branch, so the branch is never merged.
"""
import collections
import copy
import itertools
import json
import pathlib
import random
import re
import subprocess
import sys

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[1]
LAB = ROOT / "lab"
ROUTERS = list("ABCDEFGH")
HOSTS = ("client", "checkout", "database", "dns")
ROUTER_LINKS = 10
BASE = "origin/main"            # v6, the source of everything that stays the same
PARTS = 3                       # GitHub jobs that share the runs


def from_v6(path):
    return subprocess.run(["git", "show", f"{BASE}:{path}"], cwd=ROOT, capture_output=True, text=True, check=True).stdout


# ---------------------------------------------------------------- the network

def ways(neighbours, start):
    """Distance from start, and the number of shortest ways, for every router."""
    distance, count, queue = {start: 0}, {start: 1}, collections.deque([start])
    while queue:
        here = queue.popleft()
        for there in neighbours[here]:
            if there not in distance:
                distance[there], count[there] = distance[here] + 1, 0
                queue.append(there)
            if distance[there] == distance[here] + 1:
                count[there] += count[here]
    return distance, count


def shortest(neighbours, start, end):
    distance, _ = ways(neighbours, end)
    nodes = [start]
    while nodes[-1] != end:
        nodes.append(min(n for n in neighbours[nodes[-1]] if distance[n] == distance[nodes[-1]] - 1))
    return [frozenset(pair) for pair in zip(nodes, nodes[1:])]


def draw(seed):
    """The network of a seed, or None when it misses a condition."""
    rng = random.Random(seed)
    order = ROUTERS[:]
    rng.shuffle(order)
    edges = {frozenset((order[i], rng.choice(order[:i]))) for i in range(1, len(order))}
    rest = [frozenset(pair) for pair in itertools.combinations(ROUTERS, 2) if frozenset(pair) not in edges]
    rng.shuffle(rest)
    edges |= set(rest[:ROUTER_LINKS - len(edges)])
    neighbours = {r: sorted(n for e in edges if r in e for n in e - {r}) for r in ROUTERS}
    place = dict(zip(HOSTS, rng.sample(ROUTERS, len(HOSTS))))
    # At most 4 links between routers on one router.
    if max(map(len, neighbours.values())) > 4:
        return None
    # One shortest way from every router to every host, so there is no doubt which way the traffic takes.
    if any(count != 1 for host in HOSTS for count in ways(neighbours, place[host])[1].values()):
        return None
    way = {name: shortest(neighbours, place[a], place[b]) for name, a, b in (
        ("client to checkout", "client", "checkout"), ("checkout to database", "checkout", "database"),
        ("checkout to dns", "checkout", "dns"))}
    calls = set(way["client to checkout"]) | set(way["checkout to database"])
    # Longer calls than one hop, a link that both calls share, a link that only the DNS lookups use, and spare links.
    if len(way["client to checkout"]) < 2 or len(way["checkout to database"]) < 3:
        return None
    if not set(way["client to checkout"]) & set(way["checkout to database"]) or not set(way["checkout to dns"]) - calls:
        return None
    if len(edges - calls - set(way["checkout to dns"])) < 2:
        return None
    return {"edges": edges, "neighbours": neighbours, "place": place, "way": way}


def topology_of(net, rng):
    """topology.yaml as a document: link numbers, directions, addresses and capacities are drawn too."""
    pairs = sorted(tuple(sorted(e)) for e in net["edges"]) + [(net["place"][h], h) for h in HOSTS]
    rng.shuffle(pairs)
    nodes = {n: {"id": n, "type": "router" if n in ROUTERS else "host"} for n in (*ROUTERS, *HOSTS)}
    for node in nodes.values():
        if node["id"] in ("checkout", "database"):
            node["services"] = [node["id"]]
        node["aliases"] = [node["id"]] + ([node["id"].lower()] if node["id"] in ROUTERS else ["dnsmasq"] if node["id"] == "dns" else [])
        node["interfaces"] = []
    links, number = [], 20
    for pair in pairs:
        number += 1
        between_routers = pair[1] in ROUTERS
        if between_routers and rng.random() < 0.5:
            pair = pair[::-1]
        ends = []
        for i, name in enumerate(pair):
            port = {"id": f"{name}:eth{len(nodes[name]['interfaces'])}",
                    "ip": f"10.40.{number}.{i + 1 if name in ROUTERS else 10}", "link": f"L{number}"}
            nodes[name]["interfaces"].append(port)
            nodes[name]["aliases"].append(port["ip"])
            ends.append(port["id"])
        links.append({"id": f"L{number}", "a": ends[0], "b": ends[1],
                      "capacity_mbps": rng.choice((10, 20)) if between_routers else 100, "subnet": f"10.40.{number}.0/24"})
    return {"version": 1, "nodes": list(nodes.values()), "links": links}


def write_topology(topology, seed):
    """In the one-line style of v6, which lab-check.sh reads."""
    out = [f"# The pilot network, drawn by pilot/make_network.py (seed {seed}). Same rules as v6; see pilot/README.md.", "",
           "version: 1", "", "nodes:"]
    for n in topology["nodes"]:
        out += [f"  - id: {n['id']}", f"    type: {n['type']}"]
        out += [f"    services: [{', '.join(n['services'])}]"] if "services" in n else []
        out += [f"    aliases: [{', '.join(n['aliases'])}]", "    interfaces:"]
        out += [f"      - {{id: \"{i['id']}\", ip: {i['ip']}, link: {i['link']}}}" for i in n["interfaces"]] + [""]
    out += ["links:"]
    out += [f"  - {{id: {k['id']}, a: \"{k['a']}\", b: \"{k['b']}\", capacity_mbps: {k['capacity_mbps']}, subnet: {k['subnet']}}}"
            for k in topology["links"]]
    (LAB / "topology.yaml").write_text("\n".join(out) + "\n")


# ---------------------------------------------------------------- the lab files

class Lookup:
    def __init__(self, topology, net):
        self.links = {k["id"]: k for k in topology["links"]}
        self.ports = {i["id"]: i for n in topology["nodes"] for i in n["interfaces"]}
        self.of_node = {n["id"]: n["interfaces"] for n in topology["nodes"]}
        self.ip = {h: self.of_node[h][0]["ip"] for h in HOSTS}
        self.by_pair = {frozenset((k["a"].split(":")[0], k["b"].split(":")[0])): k["id"] for k in topology["links"]}
        self.net = net

    def ends(self, link):
        return self.links[link]["a"], self.links[link]["b"]

    def far(self, port):
        a, b = self.ends(self.ports[port]["link"])
        return b if port == a else a


def routes(look):
    """{node: [(subnet, next hop)]}: hosts send everything to their router, routers know every subnet."""
    distance = {r: ways(look.net["neighbours"], r)[0] for r in ROUTERS}
    table = {h: [("default", look.ports[look.far(f"{h}:eth0")]["ip"])] for h in HOSTS}
    for router in ROUTERS:
        table[router] = []
        for link in look.links.values():
            at = sorted({end.split(":")[0] for end in look.ends(link["id"])} & set(ROUTERS), key=lambda r: (distance[router][r], r))
            if router in at:
                continue
            hop = shortest(look.net["neighbours"], router, at[0])[0]
            port = next(p["id"] for p in look.of_node[router] if p["link"] == look.by_pair[hop])
            table[router].append((link["subnet"], look.ports[look.far(port)]["ip"]))
    return table


def write_routes(look):
    out = ["#!/bin/sh", "# Static routes of the pilot network, written by pilot/make_network.py: the shortest way by number of links.",
           "set -eu", "", 'case "$(hostname)" in']
    for node, table in routes(look).items():
        out += [f"  {node})"] + [f"    ip route replace {subnet} via {hop}" for subnet, hop in table] + ["    ;;"]
    out += ["  *)", '    echo "No routing configuration for $(hostname)"', "    exit 1", "    ;;", "esac", "",
            'echo "Routing configured on $(hostname)"']
    (LAB / "apply-routes.sh").write_text("\n".join(out) + "\n")


def write_compose(look):
    v6 = yaml.safe_load(from_v6("lab/compose.yaml"))
    old, services = v6["services"], {}
    beside = look.net["place"]
    for router in ROUTERS:
        service = copy.deepcopy(old["R1"])
        service.update(container_name=f"pathlens-{router.lower()}", hostname=router)
        services[router] = service
        for kind in ("node-exporter", "blackbox"):
            helper = copy.deepcopy(old[f"{kind}-r1"])
            helper.update(container_name=f"pathlens-{kind}-{router.lower()}", network_mode=f"service:{router}")
            services[f"{kind}-{router.lower()}"] = helper
    for name, service in old.items():
        if not re.fullmatch(r"R\d|(node-exporter|blackbox)-r\d", name):
            services[name] = copy.deepcopy(service)
    for node, ports in look.of_node.items():
        management = "management" in (services[node]["networks"] or {})
        services[node]["environment"]["TBF"] = " ".join(
            f"{p['id'].split(':')[1]}:{look.links[p['link']]['capacity_mbps']}" for p in ports)
        services[node]["networks"] = {p["link"]: {"interface_name": p["id"].split(":")[1], "ipv4_address": p["ip"]} for p in ports}
        if management:
            services[node]["networks"]["management"] = {"interface_name": f"eth{len(ports)}"}
    services["checkout"]["dns"] = [look.ip["dns"]]
    load = services["client-load"]
    load["command"] = [part.replace("10.0.5.10", look.ip["checkout"]) for part in load["command"]]
    exporter = services["postgres-exporter"]
    exporter["network_mode"] = f"service:{beside['database']}"
    exporter["environment"]["DATA_SOURCE_URI"] = f"{look.ip['database']}:5432/checkout?sslmode=disable"
    exporter["depends_on"][beside["database"]] = exporter["depends_on"].pop("R3")
    networks = {k["id"]: {"name": f"topology_{k['id']}", "internal": True, "ipam": {"config": [
        {"subnet": k["subnet"], "gateway": k["subnet"].replace(".0/24", ".254")}]}} for k in look.links.values()}
    text = yaml.safe_dump({"services": services, "networks": networks}, sort_keys=False, width=1000)
    if re.search(r"10\.0\.\d|\bR\d\b", text):
        raise SystemExit("lab/compose.yaml still names a part of v6")
    (LAB / "compose.yaml").write_text("# Written by pilot/make_network.py from the lab/compose.yaml of v6.\n" + text)


def write_monitoring(look):
    module_of = lambda port: "icmp_" + port.replace(":", "_").lower()  # noqa: E731
    probes = [(k["a"], k["b"]) for k in look.links.values()]
    probes += [(b, a) for a, b in probes if b.split(":")[0] in ROUTERS]

    prometheus = yaml.safe_load(from_v6("lab/prometheus.yml"))
    jobs = {j["job_name"]: j for j in prometheus["scrape_configs"]}
    jobs["blackbox-icmp"]["static_configs"] = [
        {"targets": [look.ports[to]["ip"]], "labels": {"module": module_of(port), "exporter": f"{port.split(':')[0]}:9115",
                                                      "src": port.split(":")[0], "src_if": port, "dst": to.split(":")[0]}} for port, to in probes]
    jobs["uptime_checkout"]["static_configs"][0]["targets"] = [f"http://{look.ip['checkout']}:8080/products"]
    # As on v6: from the router beside the dns host, and the database metrics from the router beside the database.
    beside = look.net["place"]
    jobs["dns_lookup"]["static_configs"][0] = {"targets": [f"{look.ip['dns']}:53"], "labels": {"src": beside["dns"], "dst": "dns"}}
    jobs["dns_lookup"]["relabel_configs"][-1]["replacement"] = f"pathlens-{beside['dns'].lower()}:9115"
    for name in ("node-exporter-fast", "node-exporter-slow"):
        jobs[name]["static_configs"] = [{"targets": [f"pathlens-{r.lower()}:9100"], "labels": {"node": r}} for r in ROUTERS]
    jobs["postgres-exporter"]["static_configs"][0]["targets"] = [f"pathlens-{beside['database'].lower()}:9187"]
    (LAB / "prometheus.yml").write_text(yaml.safe_dump(prometheus, sort_keys=False, width=1000))

    blackbox = yaml.safe_load(from_v6("lab/blackbox.yml"))
    icmp = blackbox["modules"]["icmp_r1_eth0"]
    modules = {}
    for port, _ in probes:
        modules[module_of(port)] = copy.deepcopy(icmp)
        modules[module_of(port)]["icmp"]["source_ip_address"] = look.ports[port]["ip"]
    modules |= {name: blackbox["modules"][name] for name in ("http_uptime", "dns_database")}
    modules["dns_database"]["dns"]["validate_answer_rrs"]["fail_if_none_matches_regexp"] = [
        ".*\\t" + look.ip["database"].replace(".", "\\.") + "$"]
    (LAB / "blackbox.yml").write_text(yaml.safe_dump({"modules": modules}, sort_keys=False, width=1000))

    names = from_v6("lab/dnsmasq.conf")
    for host, was in (("database", "10.0.6.10"), ("checkout", "10.0.5.10"), ("dns", "10.0.4.10")):
        names = names.replace(was, look.ip[host])
    (LAB / "dnsmasq.conf").write_text(names)
    firewall = from_v6("lab/allow-lab-forwarding.sh").replace("10.0.0.0/21", "10.40.0.0/18")
    (LAB / "allow-lab-forwarding.sh").write_text(firewall)
    # The runner's health check counts the probes: every link probe, the uptime probe and the DNS probe.
    runner = from_v6("scripts/faults/fault_runner.py")
    runner = re.sub(r"PROBE_SERIES = 10 .*", f"PROBE_SERIES = {len(probes) + 2}", runner)
    (ROOT / "scripts/faults/fault_runner.py").write_text(runner)


# ---------------------------------------------------------------- the faults

def plan_of(look, rng):
    """[{scenario, group, expected}]. `expected` is the part we break, or none when no call can feel it."""
    way = {name: [look.by_pair[e] for e in edges] for name, edges in look.net["way"].items()}
    calls = sorted(set(way["client to checkout"]) | set(way["checkout to database"]))
    dns_only = sorted(set(way["checkout to dns"]) - set(calls))
    spare = sorted(look.by_pair[e] for e in look.net["edges"] if look.by_pair[e] not in {*calls, *dns_only})
    host_links = [look.ports[f"{h}:eth0"]["link"] for h in ("client", "checkout", "database")]
    shared = [k for k in way["client to checkout"] if k in way["checkout to database"]]
    kinds = {"delay": ("link_delay", "netem", {"delay_ms": 200}, 90), "loss": ("link_loss", "netem", {"loss_pct": 5}, 90),
             "full": ("link_congestion", "iperf3", {}, 60), "down": ("link_down", "ip_link", {}, 60),
             "burst": ("microburst", "iperf3_bursts", {"bursts": 5, "burst_s": 2, "gap_s": 13}, 75)}
    plan = []

    def add(group, sid, fault, variant, target, parameters, duration, expected):
        plan.append({"group": group, "expected": expected, "scenario": {
            "scenario_id": sid, "fault_type": fault, "variant": variant, "target": target, "parameters": parameters, "duration_s": duration}})

    def on_link(group, link, kind, expected=True, **change):
        fault, variant, parameters, duration = kinds[kind]
        # Broken at either end, but only routers are touched.
        port = rng.choice([p for p in look.ends(link) if p.split(":")[0] in ROUTERS])
        suffix = "".join(f"-{int(v)}" for v in change.values())
        add(group, f"{kind}{suffix}-{link.lower()}", fault, variant, port, {**parameters, **change}, duration,
            {"kind": "link", "id": link} if expected else None)

    for link in calls:
        for kind in ("delay", "loss", "full", "down"):
            on_link("link on a call", link, kind)
    for link, kind in zip(host_links, rng.sample(("delay", "loss", "down"), 3)):
        on_link("link to a host", link, kind)
    for kind in ("delay", "down"):
        on_link("link that only DNS uses", rng.choice(dns_only), kind)
    others = [k for k in calls if k not in shared]
    for link in (rng.choice(shared), rng.choice(others)):
        on_link("weak", link, "delay", delay_ms=15)
        on_link("weak", link, "loss", loss_pct=2)
    on_link("weak", rng.choice(calls), "burst")
    add("host", "dns-stop", "dns_failure", "stop", "dns", {}, 90, {"kind": "node", "id": "dns"})
    add("host", "dns-delay", "dns_failure", "delay", "dns", {"delay_ms": 300}, 90, {"kind": "node", "id": "dns"})
    add("host", "db-overload", "db_overload", "heavy_queries", "database", {"sessions": 16}, 90, {"kind": "node", "id": "database"})
    add("host", "cpu-checkout", "cpu_saturation", "busy_loops", "checkout", {"workers": 8}, 90, {"kind": "node", "id": "checkout"})
    for link, kind in zip(rng.sample(spare, 3), ("delay", "full", "down")):
        on_link("control: spare link", link, kind, expected=False)
    for number in (1, 2):
        add("control: nothing broken", f"none-traffic-{number}", "none_double_traffic", "requests", "client", {"requests": 450}, 90, None)
    router = rng.choice(sorted({look.ports[p]["id"].split(":")[0] for k in calls for p in look.ends(k)}))
    add("control: nothing broken", "none-collectors", "none_collector_restart", "restart", router, {}, 60, None)
    order = plan[:]
    rng.shuffle(order)
    for i, entry in enumerate(order):
        entry["part"] = i % PARTS + 1
    return order, way, spare


def write_catalogue(look, plan):
    """The commands of v6, with the ports of this network. Two entries that break nothing are new."""
    catalogue = json.loads(from_v6("contracts/ai/scenario-catalogue.json"))
    catalogue["topology_version"] = "pilot"
    old = catalogue["containers"]
    catalogue["containers"] = {**{r: f"pathlens-{r.lower()}" for r in ROUTERS}, **{h: old[h] for h in HOSTS}}
    router_ports = [p for p in look.ports if p.split(":")[0] in ROUTERS]
    for fault in catalogue["fault_types"]:
        if fault["target_kind"] == "interface":
            if fault["max_link_capacity_mbps"]:
                fault["max_link_capacity_mbps"] = 20
            limit = fault["max_link_capacity_mbps"] or 100
            fault["allowed_targets"] = [p for p in router_ports if look.links[look.ports[p]["link"]]["capacity_mbps"] <= limit]
    like = next(f for f in catalogue["fault_types"] if f["fault_type"] == "cpu_saturation")

    def nothing(number, name, title, layer, targets, variant, parameters, inject, notes):
        entry = copy.deepcopy(like)
        entry.update(fault_no=number, fault_type=name, name=title, layer=layer, allowed_targets=targets, negative_case=True,
                     expected_signals=["No part is broken: no incident is expected"],
                     variants={variant: {"parameters": parameters, "inject": inject, "undo": [], "confirmed_on_lab": False, "notes": notes}})
        catalogue["fault_types"].append(entry)

    request = ('curl -s -o /dev/null -m 5 -X POST -H "Content-Type: application/json" -d "{{\\"product_id\\": 1, \\"quantity\\": 1}}" '
               f'http://{look.ip["checkout"]}:8080/checkout')
    nothing(9, "none_double_traffic", "Not a fault: twice the normal traffic", "application", ["client"], "requests",
            {"requests": {"type": "number", "default": 450, "min": 1, "max": 5000, "unit": "count"}},
            [f"docker exec -d {{container}} sh -c 'for i in $(seq {{requests}}); do {request} & sleep 0.2; done'"],
            "The same request as client-load, 5 more each second. Ends by itself.")
    nothing(10, "none_collector_restart", "Not a fault: the collectors of one router restart", "application", ROUTERS, "restart", {},
            ["docker restart {container_prefix}".replace("{container_prefix}", f"pathlens-{kind}-" + router) for router in
             [next(e["scenario"]["target"] for e in plan if e["scenario"]["fault_type"] == "none_collector_restart").lower()]
             for kind in ("blackbox", "node-exporter")],
            "The network keeps working; only the measuring programs of one router are away for some seconds.")
    catalogue["scenarios"] = [e["scenario"] for e in sorted(plan, key=lambda e: (e["group"], e["scenario"]["scenario_id"]))]
    catalogue["evaluation"]["repeats_per_scenario"] = 1
    (ROOT / "contracts/ai/scenario-catalogue.json").write_text(json.dumps(catalogue, indent=2, ensure_ascii=False) + "\n")


def main():
    seed = next(s for s in itertools.count(1) if draw(s))
    net = draw(seed)
    rng = random.Random(f"pilot-{seed}")
    topology = topology_of(net, rng)
    look = Lookup(topology, net)
    write_topology(topology, seed)
    write_routes(look)
    write_compose(look)
    write_monitoring(look)
    plan, way, spare = plan_of(look, rng)
    write_catalogue(look, plan)
    host_link = lambda h: look.ports[f"{h}:eth0"]["link"]  # noqa: E731
    document = {"seed": seed, "paths": {name: [host_link(name.split(" to ")[0]), *links, host_link(name.split(" to ")[1])] for name, links in way.items()},
                "spare_links": spare, "runs": plan}
    (ROOT / "pilot/plan.json").write_text(json.dumps(document, indent=1) + "\n")
    seed_sql = subprocess.run([sys.executable, "scripts/platform_seed.py", "lab/topology.yaml", "--version-label", "pilot"],
                              cwd=ROOT, capture_output=True, text=True, check=True).stdout
    (ROOT / "db/platform/002_seed.sql").write_text(seed_sql)
    print(f"seed {seed}: {len(ROUTERS)} routers, {len(topology['links'])} links, {len(plan)} runs")


if __name__ == "__main__":
    main()
