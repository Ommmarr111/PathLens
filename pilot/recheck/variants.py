"""Writes changed copies of the pilot's stored evidence: python3 pilot/recheck/variants.py <folder of extracted parts> <out>

The parts are pilot/results/part-<n>.tar.xz, each extracted into <folder>/part-<n>. Nothing is measured again here.
"""
import copy
import json
import pathlib
import random
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
MISSING = {"baseline": None, "current": None, "max": None, "status": "no_data"}
DRAWS = 10


def load(parts):
    runs = json.loads((ROOT / "pilot/results/results.json").read_text())["runs"]
    return {r["scenario_id"]: json.loads((parts / f"part-{r['part']}/{r['incident_id']}.bundle.json").read_text())
            for r in runs if r["incident_id"]}


def entry(bundle, link):
    return next(k for k in bundle["links"] if k["link_id"] == link)


def renamed(source, link, a, b, capacity):
    """The readings of one router link under the name of another one."""
    new, (a_node, b_node) = copy.deepcopy(source), (a.split(":")[0], b.split(":")[0])
    new.update(link_id=link, measured_at=a, capacity_mbps=capacity)
    new["probes"][0].update(src_if=a, dst=b_node)
    new["probes"][1].update(src_if=b, dst=a_node)
    new["utilisation"][0].update(from_node=a_node, to_node=b_node)
    new["utilisation"][1].update(from_node=b_node, to_node=a_node)
    return new


def with_dns_links(bundles, scenario, as_path):
    """Adds what the evidence lacks. For the two faults on L22, its readings are those of L33 under the same fault."""
    bundle, quiet = copy.deepcopy(bundles[scenario]), entry(bundles["delay-l21"], "L33")
    broken = {"delay-l22": "delay-l33", "down-l22": "down-l33"}.get(scenario)
    links = [renamed(entry(bundles[broken], "L33") if broken else quiet, "L22", "E:eth1", "D:eth0", 20)]
    if as_path:         # Evidence:DependsOn = database,dns
        hops = copy.deepcopy(bundle["paths"][1]["hops"][:3])
        for link, start, end, capacity in (("L22", "E:eth1", "D:eth0", 20), ("L24", "D:eth1", "dns:eth0", 100)):
            hops.append({"hop_no": len(hops) + 1, "link_id": link, "from_node": start.split(":")[0], "to_node": end.split(":")[0],
                         "capacity_mbps": capacity, "egress_interface": start, "ingress_interface": end})
        bundle["paths"].append({**bundle["paths"][1], "to": "dns", "hops": hops, "links": [h["link_id"] for h in hops],
                                "routers": ["C", "B", "E", "D"]})
    else:               # Evidence:ExtraHosts = dns,D, which brings every link of router D
        links += [renamed(quiet, "L25", "A:eth1", "D:eth2", 20), renamed(quiet, "L27", "D:eth3", "H:eth0", 10)]
    bundle["links"] = sorted(bundle["links"] + links, key=lambda k: k["link_id"])
    old = bundle["candidates"]
    bundle["candidates"] = (
        sorted([c for c in old if c["kind"] == "link"] + [{"kind": "link", "id": k["link_id"], "layer": "network"} for k in links],
               key=lambda c: c["id"])
        + sorted([c for c in old if c["kind"] == "node"] + [{"kind": "node", "id": "D", "layer": "network"}],
                 key=lambda c: (len(c["id"]) > 1, c["id"])))
    bundle["nodes"].append({**next(n for n in bundle["nodes"] if n["node_id"] == "E"), "node_id": "D"})
    return bundle


def pings_missing(bundle):
    bundle = copy.deepcopy(bundle)
    for probe in (p for k in bundle["links"] for p in k["probes"]):
        probe.update(loss_pct=MISSING, latency_ms=MISSING)
    return bundle


def some_routers_silent(bundle, share, seed):
    """Hides the pings and the port counters of routers drawn at random. When no ping is left, the pings are left out."""
    bundle, routers, rng = copy.deepcopy(bundle), list("ABCDEFGH"), random.Random(seed)
    rng.shuffle(routers)
    silent = set(routers[:round(len(routers) * (1 - share))])
    for link in bundle["links"]:
        for probe in link["probes"]:
            if probe["src_if"].split(":")[0] in silent:
                probe.update(loss_pct=MISSING, latency_ms=MISSING)
        if link["measured_at"].split(":")[0] in silent:
            link["qdisc_drops_per_s"] = MISSING
            for direction in link["utilisation"]:
                direction["util_pct"] = MISSING
    if all(p["latency_ms"]["status"] != "ok" for k in bundle["links"] for p in k["probes"]):
        for link in bundle["links"]:
            link["probes"] = []
    return bundle


def main(parts, out):
    bundles = load(parts)
    variants = {"as-is": lambda s: bundles[s], "dns-as-extra-router": lambda s: with_dns_links(bundles, s, False),
                "dns-as-path": lambda s: with_dns_links(bundles, s, True), "pings-marked-missing": lambda s: pings_missing(bundles[s])}
    for share in (0.75, 0.5, 0.25, 0):
        for draw in range(DRAWS if share else 1):
            variants[f"routers-{share:.0%}-{draw}"] = lambda s, share=share, draw=draw: some_routers_silent(bundles[s], share, f"{s}-{draw}")
    for name, change in variants.items():
        (out / name).mkdir(parents=True, exist_ok=True)
        for scenario in bundles:
            (out / name / f"{scenario}.bundle.json").write_text(json.dumps(change(scenario)))


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]))
