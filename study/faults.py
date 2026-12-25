"""The ten runs of a network: which fault, where, and in which order. Used by networks.py.

Every network gets the same roles, and chance decides the rest:
- six faults on links, each on another link: strong and weak delay, strong and weak loss, a full link, a link that is down.
  The links are drawn from all links that traffic of the service crosses, also those that only DNS lookups use.
- two faults on hosts: the DNS server (stopped or slow) and a busy host (database or application). `deal` gives each
  variant to half of the networks.
- two controls, with nothing broken: twice the normal traffic, and a restart of the collectors of one router.

Every run lasts three minutes. PathLens stores its evidence about 65 s after it opens an incident, so the fault is still
there at that moment (the pilot showed what happens when it is not).
"""
import copy
import json

DURATION_S = 180
ON_LINKS = {
    "delay-strong": ("link_delay", "netem", {"delay_ms": 200}),
    "delay-weak": ("link_delay", "netem", {"delay_ms": 15}),
    "loss-strong": ("link_loss", "netem", {"loss_pct": 5}),
    "loss-weak": ("link_loss", "netem", {"loss_pct": 2}),
    "full": ("link_congestion", "iperf3", {}),
    "down": ("link_down", "ip_link", {}),
}
ON_HOSTS = {
    "dns-stop": ("dns_failure", "stop", "dns", {}),
    "dns-slow": ("dns_failure", "delay", "dns", {"delay_ms": 300}),
    "database-busy": ("db_overload", "heavy_queries", "database", {"sessions": 16}),
    "checkout-busy": ("cpu_saturation", "busy_loops", "checkout", {"workers": 8}),
}
# Second round: the DNS program itself is slow. The delay of the first round sits on dns:eth0, which is one end of a link.
SLOW_DNS_PROGRAM = ("dns_failure", "slow_program", "dns", {"pause_s": 0.3})
DOUBLE_TRAFFIC = 5 * DURATION_S         # requests: client-load sends 5 a second, this sends 5 more
MOST_FULL_MBPS = 20                     # iperf3 fills links up to this speed; the links of the hosts have 100


def deal(networks, rng):
    """Two host faults for each network: every variant comes in half of them."""
    decks = []
    for pair in (("dns-stop", "dns-slow"), ("database-busy", "checkout-busy")):
        deck = [pair[i % 2] for i in range(networks)]
        rng.shuffle(deck)
        decks.append(deck)
    return list(zip(*decks))


def write_plan(network, on_hosts, rng, slow_dns_program=False):
    """Draws the runs, writes plan.json and returns them. `expected` is the part that we break, or none."""
    free = network.service_links()
    where = {"full": rng.choice([k for k in free if network.links[k]["capacity_mbps"] <= MOST_FULL_MBPS])}
    free.remove(where["full"])
    others = [kind for kind in ON_LINKS if kind != "full"]
    where |= dict(zip(others, rng.sample(free, len(others))))
    plan = []

    def add(group, sid, fault, variant, target, parameters, expected):
        plan.append({"group": group, "expected": expected, "scenario": {
            "scenario_id": sid, "fault_type": fault, "variant": variant, "target": target, "parameters": parameters, "duration_s": DURATION_S}})

    for kind, (fault, variant, parameters) in ON_LINKS.items():
        link = where[kind]
        # At either end, but only routers are touched: the hosts' own ports belong to the host faults.
        port = rng.choice([p for p in network.ends(link) if p.split(":")[0] in network.routers])
        add("link", f"{kind}-{link.lower()}", fault, variant, port, parameters, {"kind": "link", "id": link})
    for name in on_hosts:
        fault, variant, target, parameters = SLOW_DNS_PROGRAM if name == "dns-slow" and slow_dns_program else ON_HOSTS[name]
        add("host", name, fault, variant, target, parameters, {"kind": "node", "id": target})
    add("control", "none-traffic", "none_double_traffic", "requests", "client", {"requests": DOUBLE_TRAFFIC}, None)
    busy = sorted({p.split(":")[0] for k in network.service_links() for p in network.ends(k)} & set(network.routers))
    add("control", "none-collectors", "none_collector_restart", "restart", rng.choice(busy), {}, None)
    rng.shuffle(plan)
    from networks import FOLDER, TRAFFIC
    document = {"network": network.name, "ways": {name: network.way(*pair) for name, pair in TRAFFIC.items()},
                "dns_only_links": network.dns_only_links(), "extra_hosts": network.extra_hosts(), "evidence_links": network.evidence_links(),
                "runs": plan}
    (FOLDER / network.name / "plan.json").write_text(json.dumps(document, indent=1) + "\n", encoding="utf-8")
    return plan


def catalogue(v6, network, plan):
    """The fault commands of v6 for the ports of this network, and the two controls, which are not in v6."""
    v6 = copy.deepcopy(v6)
    old = v6["containers"]
    v6["topology_version"] = network.name
    v6["containers"] = {n: old[n] if n in network.ip else f"pathlens-{n.lower()}" for n in (*network.routers, *network.ip)}
    ports = [p for p in network.ports if p.split(":")[0] in network.routers]
    for fault in v6["fault_types"]:
        if fault["target_kind"] == "interface":
            if fault["max_link_capacity_mbps"]:
                fault["max_link_capacity_mbps"] = MOST_FULL_MBPS
            limit = fault["max_link_capacity_mbps"] or 100
            fault["allowed_targets"] = [p for p in ports if network.links[network.ports[p]["link"]]["capacity_mbps"] <= limit]
        if fault["fault_type"] == "link_down":
            # v6 breaks only links between routers. A host's scripts are in its node's container, not in that of its program.
            run = next(r["scenario"] for r in plan if r["scenario"]["fault_type"] == "link_down")
            peer = network.far(run["target"]).split(":")[0]
            for variant in fault["variants"].values():
                variant["undo"] = [c.replace("{peer_container}", f"pathlens-{peer.lower()}") for c in variant["undo"]]
    like = next(f for f in v6["fault_types"] if f["fault_type"] == "cpu_saturation")

    def control(number, name, title, targets, variant, parameters, inject, notes):
        entry = copy.deepcopy(like)
        entry.update(fault_no=number, fault_type=name, name=title, allowed_targets=targets,
                     expected_signals=["No part is broken: no incident is expected"],
                     variants={variant: {"parameters": parameters, "inject": inject, "undo": [], "confirmed_on_lab": True, "notes": notes}})
        v6["fault_types"].append(entry)

    request = ('curl -s -o /dev/null -m 5 -X POST -H "Content-Type: application/json" -d "{{\\"product_id\\": 1, \\"quantity\\": 1}}" '
               f'http://{network.ip["checkout"]}:8080/checkout')
    control(9, "none_double_traffic", "Not a fault: twice the normal traffic", ["client"], "requests",
            {"requests": {"type": "number", "default": DOUBLE_TRAFFIC, "min": 1, "max": 5000, "unit": "count"}},
            [f"docker exec -d {{container}} sh -c 'for i in $(seq {{requests}}); do {request} & sleep 0.2; done'"],
            "The same request as client-load, 5 more each second. Ends by itself.")
    router = next(r["scenario"]["target"] for r in plan if r["scenario"]["fault_type"] == "none_collector_restart")
    control(10, "none_collector_restart", "Not a fault: the collectors of one router restart", [router], "restart", {},
            [f"docker restart pathlens-{kind}-{router.lower()}" for kind in ("blackbox", "node-exporter")],
            "The network keeps working; only the measuring programs of one router are away for some seconds.")
    v6["scenarios"] = [r["scenario"] for r in plan]
    used = {s["fault_type"] for s in v6["scenarios"]}
    v6["fault_types"] = [f for f in v6["fault_types"] if f["fault_type"] in used]
    v6["evaluation"].update(repeats_per_scenario=1, min_runs=len(plan))
    return v6
