"""Turns the lab of this checkout into one of the study's networks.

    python3 study/lab.py <network>          prints STUDY_EXTRA_HOSTS=<value> for study/compose.yaml

Meant for a throw-away checkout such as a GitHub runner: it overwrites the lab files, the seed of the map, the fault list
and the number of probes in the fault runner. `git checkout .` brings v6 back. Everything that is not about the network
(images, commands, limits, scrape times, load) is copied from the committed files of v6.
"""
import copy
import json
import pathlib
import re
import subprocess
import sys

import yaml

import faults
from networks import FOLDER, HOSTS, ROOT, Network, ways

LAB = ROOT / "lab"


def committed(path):
    return subprocess.run(["git", "show", f"HEAD:{path}"], cwd=ROOT, capture_output=True, text=True, check=True).stdout


def routes(net):
    """{node: [(subnet, next hop)]}: hosts send everything to their router, routers know every subnet."""
    distance = {r: ways(net.neighbours, r)[0] for r in net.routers}
    table = {h: [("default", net.ports[net.far(f"{h}:eth0")]["ip"])] for h in HOSTS}
    for router in net.routers:
        table[router] = []
        for link in net.links.values():
            at = sorted({end.split(":")[0] for end in net.ends(link["id"])} & set(net.routers), key=lambda r: (distance[router][r], r))
            if router in at:
                continue
            hop = net.by_pair[frozenset(net.routers_between(router, at[0])[:2])]
            port = next(p["id"] for p in net.of_node[router] if p["link"] == hop)
            table[router].append((link["subnet"], net.ports[net.far(port)]["ip"]))
    return table


def routes_script(net):
    out = ["#!/bin/sh", f"# Static routes of {net.name}, written by study/lab.py: the shortest way by number of links.", "set -eu", "",
           'case "$(hostname)" in']
    for node, table in routes(net).items():
        out += [f"  {node})"] + [f"    ip route replace {subnet} via {hop}" for subnet, hop in table] + ["    ;;"]
    out += ["  *)", '    echo "No routing configuration for $(hostname)"', "    exit 1", "    ;;", "esac", "",
            'echo "Routing configured on $(hostname)"']
    return "\n".join(out) + "\n"


def compose(net):
    v6 = yaml.safe_load(committed("lab/compose.yaml"))
    old, services = v6["services"], {}
    for router in net.routers:
        services[router] = {**copy.deepcopy(old["R1"]), "container_name": f"pathlens-{router.lower()}", "hostname": router}
        for kind in ("node-exporter", "blackbox"):
            services[f"{kind}-{router.lower()}"] = {
                **copy.deepcopy(old[f"{kind}-r1"]), "container_name": f"pathlens-{kind}-{router.lower()}", "network_mode": f"service:{router}"}
    for name, service in old.items():
        if not re.fullmatch(r"R\d|(node-exporter|blackbox)-r\d", name):
            services[name] = copy.deepcopy(service)
    for node, ports in net.of_node.items():
        management = "management" in services[node]["networks"]
        services[node]["environment"]["TBF"] = " ".join(f"{p['id'].split(':')[1]}:{net.links[p['link']]['capacity_mbps']}" for p in ports)
        services[node]["networks"] = {p["link"]: {"interface_name": p["id"].split(":")[1], "ipv4_address": p["ip"]} for p in ports}
        if management:
            services[node]["networks"]["management"] = {"interface_name": f"eth{len(ports)}"}
    services["checkout"]["dns"] = [net.ip["dns"]]
    load = services["client-load"]
    load["command"] = [part.replace("10.0.5.10", net.ip["checkout"]) for part in load["command"]]
    # As on v6: the database exporter lives in the router beside the database.
    exporter = services["postgres-exporter"]
    exporter["network_mode"] = f"service:{net.place['database']}"
    exporter["environment"]["DATA_SOURCE_URI"] = f"{net.ip['database']}:5432/checkout?sslmode=disable"
    exporter["depends_on"][net.place["database"]] = exporter["depends_on"].pop("R3")
    links = {k["id"]: {"name": f"topology_{k['id']}", "internal": True, "ipam": {"config": [
        {"subnet": k["subnet"], "gateway": k["subnet"].replace(".0/24", ".254")}]}} for k in net.links.values()}
    return {"services": services, "networks": links}


def probes(net):
    """(from port, to port) of every ping: from the a end of a link, and back when the b end is a router too."""
    pairs = [net.ends(k) for k in net.links]
    return pairs + [(b, a) for a, b in pairs if b.split(":")[0] in net.routers]


def module(port):
    return "icmp_" + port.replace(":", "_").lower()


def prometheus(net):
    document = yaml.safe_load(committed("lab/prometheus.yml"))
    jobs = {j["job_name"]: j for j in document["scrape_configs"]}
    jobs["blackbox-icmp"]["static_configs"] = [
        {"targets": [net.ports[to]["ip"]],
         "labels": {"module": module(port), "exporter": f"{port.split(':')[0]}:9115", "src": port.split(":")[0], "src_if": port, "dst": to.split(":")[0]}}
        for port, to in probes(net)]
    jobs["uptime_checkout"]["static_configs"][0]["targets"] = [f"http://{net.ip['checkout']}:8080/products"]
    # As on v6: DNS lookups are tried from the router beside the dns host.
    beside = net.place["dns"]
    jobs["dns_lookup"]["static_configs"][0] = {"targets": [f"{net.ip['dns']}:53"], "labels": {"src": beside, "dst": "dns"}}
    jobs["dns_lookup"]["relabel_configs"][-1]["replacement"] = f"pathlens-{beside.lower()}:9115"
    for name in ("node-exporter-fast", "node-exporter-slow"):
        jobs[name]["static_configs"] = [{"targets": [f"pathlens-{r.lower()}:9100"], "labels": {"node": r}} for r in net.routers]
    jobs["postgres-exporter"]["static_configs"][0]["targets"] = [f"pathlens-{net.place['database'].lower()}:9187"]
    return document


def blackbox(net):
    v6 = yaml.safe_load(committed("lab/blackbox.yml"))["modules"]
    modules = {}
    for port, _ in probes(net):
        modules[module(port)] = copy.deepcopy(v6["icmp_r1_eth0"])
        modules[module(port)]["icmp"]["source_ip_address"] = net.ports[port]["ip"]
    modules |= {name: v6[name] for name in ("http_uptime", "dns_database")}
    modules["dns_database"]["dns"]["validate_answer_rrs"]["fail_if_none_matches_regexp"] = [
        ".*\\t" + net.ip["database"].replace(".", "\\.") + "$"]
    return {"modules": modules}


def files(net, plan):
    """{path: text} of everything that differs from one network to another."""
    note = f"# {net.name}, written by study/lab.py from the file of v6.\n"
    as_text = lambda document: note + yaml.safe_dump(document, sort_keys=False, width=1000)  # noqa: E731
    names = committed("lab/dnsmasq.conf")
    for host, was in (("database", "10.0.6.10"), ("checkout", "10.0.5.10"), ("dns", "10.0.4.10")):
        names = names.replace(was, net.ip[host])
    own_range = "10.0.0.0/21" if net.ip["dns"].startswith("10.0.") else "10.40.0.0/18"
    runner, changed = re.subn(r"PROBE_SERIES = 10 .*", f"PROBE_SERIES = {len(probes(net)) + 2}", committed("scripts/faults/fault_runner.py"))
    if changed != 1:
        raise SystemExit("PROBE_SERIES not found in the fault runner")
    catalogue = faults.catalogue(json.loads(committed("contracts/ai/scenario-catalogue.json")), net, plan["runs"])
    return {
        "lab/topology.yaml": (FOLDER / net.name / "topology.yaml").read_text(encoding="utf-8"),
        "lab/apply-routes.sh": routes_script(net),
        "lab/compose.yaml": as_text(compose(net)),
        "lab/prometheus.yml": as_text(prometheus(net)),
        "lab/blackbox.yml": as_text(blackbox(net)),
        "lab/dnsmasq.conf": names,
        "lab/allow-lab-forwarding.sh": committed("lab/allow-lab-forwarding.sh").replace("10.0.0.0/21", own_range),
        # Every ping, the uptime probe and the DNS probe: the fault runner checks that all of them are healthy.
        "scripts/faults/fault_runner.py": runner,
        "contracts/ai/scenario-catalogue.json": json.dumps(catalogue, indent=2, ensure_ascii=False) + "\n",
    }


def main(name):
    net, plan = Network.load(name), json.loads((FOLDER / name / "plan.json").read_text(encoding="utf-8"))
    written = files(net, plan)
    if name != "v6" and re.search(r"10\.0\.\d|\bR\d\b", written["lab/compose.yaml"] + written["lab/prometheus.yml"] + written["lab/blackbox.yml"]):
        raise SystemExit("a lab file still names a part of v6")
    for path, text in written.items():
        (ROOT / path).write_text(text, encoding="utf-8")
    seed = subprocess.run([sys.executable, "scripts/platform_seed.py", "lab/topology.yaml", "--version-label", name],
                          cwd=ROOT, capture_output=True, text=True, check=True).stdout
    (ROOT / "db/platform/002_seed.sql").write_text(seed, encoding="utf-8")
    print(f"STUDY_EXTRA_HOSTS={','.join(net.extra_hosts())}")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
