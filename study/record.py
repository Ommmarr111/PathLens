"""Keeps the raw values of a network's runs, and checks what the evidence was built from.

    python3 study/record.py <network> <batch folder>        after collect.py, while Prometheus still runs

Writes into the folder:
- raw.json.gz: every network, probe and processor series of the whole batch, second by second.
- ports.json: the port counters behind every evidence bundle, as they were read, so that hide.py can thin them out later.

And checks, one PASS or FAIL per line:
- the series were complete in the quiet time before each fault,
- every bundle holds exactly the links that networks.py expects, so no link of the service is missing,
- the fault was still there when the evidence was built.
"""
import gzip
import json
import pathlib
import sys
import urllib.parse
import urllib.request
from datetime import datetime

ROOT = pathlib.Path(__file__).resolve().parents[1]
PROMETHEUS = "http://localhost:9090"
SERIES = ("probe_success", "probe_duration_seconds", 'probe_icmp_duration_seconds{phase="rtt"}', 'probe_dns_duration_seconds{phase="request"}',
          'node_network_receive_bytes_total{device=~"eth.*"}', 'node_network_transmit_bytes_total{device=~"eth.*"}',
          'node_qdisc_drops_total{device=~"eth.*"}', 'container_cpu_usage_seconds_total{name!=""}')
COUNTERS = {"tx": "node_network_transmit_bytes_total", "rx": "node_network_receive_bytes_total", "drops": "node_qdisc_drops_total"}
QUIET_S = 400           # of the 420 s before each fault
COMPLETE = 0.99         # share of the one-second values that must be there, on average
MARGIN_S = 35           # ports.json starts this long before the baseline window: one reading of 30 s earlier
CHUNK_S = 3600


def ask(path, **query):
    with urllib.request.urlopen(f"{PROMETHEUS}/api/v1/{path}?" + urllib.parse.urlencode(query), timeout=120) as reply:
        return json.load(reply)["data"]["result"]


def unix(text):
    return datetime.fromisoformat(text.replace("Z", "+00:00")).timestamp()


def verdict(good, text):
    print(f"{'PASS' if good else 'FAIL'}  {text}")
    return good


def quiet_time(log):
    shares = []
    for run in log["runs"]:
        for name in ("probe_success", 'node_network_receive_bytes_total{device="eth0"}'):
            for s in ask("query", query=f"count_over_time({name}[{QUIET_S}s])", time=unix(run["start"])):
                if float(s["value"][1]) > QUIET_S / 5:          # series that are read only every 15 s are left out
                    who = s["metric"].get("src_if") or s["metric"].get("node") or s["metric"].get("job")
                    shares.append((float(s["value"][1]) / QUIET_S, who, run["scenario_id"]))
    shares.sort()
    average = sum(s[0] for s in shares) / len(shares)
    return verdict(average >= COMPLETE, f"one-second values in the quiet time: {100 * average:.2f} % there; the emptiest: "
                   + ", ".join(f"{100 * share:.1f} % ({who}, before {sid})" for share, who, sid in shares[:3]))


def raw_values(log):
    begin, end = unix(log["runs"][0]["start"]) - 420, unix(log["runs"][-1]["end"]) + 120
    raw = {}
    for name in SERIES:
        at = begin
        while at < end:
            for s in ask("query_range", query=name, start=at, end=min(at + CHUNK_S - 1, end), step=1):
                raw.setdefault(json.dumps({"name": name, **s["metric"]}, sort_keys=True), []).extend([int(t), v] for t, v in s["values"])
            at += CHUNK_S
    return raw


def port_counters(bundle):
    """{port: {tx, rx, drops: [[time, value]]}} for the port at which PathLens measures each link of the bundle."""
    end = unix(bundle["windows"]["incident"]["end"])
    span = int(end - unix(bundle["windows"]["baseline"]["start"])) + MARGIN_S
    out = {}
    for link in bundle["links"]:
        node, device = link["measured_at"].split(":")
        out[link["measured_at"]] = {}
        for short, name in COUNTERS.items():
            found = ask("query", query=f'{name}{{node="{node}",device="{device}"}}[{span}s]', time=end)
            # A port has a second queue while our tool delays or loses its packets. The queue that came last stands first, so
            # the time jumps back where the next one begins (levels.py, shaping_queue).
            found.sort(key=lambda s: -s["values"][0][0])
            out[link["measured_at"]][short] = [[round(t, 3), float(v)] for s in found for t, v in s["values"]]
    return out


def main(network, folder):
    plan = json.loads((ROOT / "study/networks" / network / "plan.json").read_text(encoding="utf-8"))
    log = json.loads((folder / "fault_log.json").read_text(encoding="utf-8"))
    good = quiet_time(log)
    raw = raw_values(log)
    with gzip.open(folder / "raw.json.gz", "wt", encoding="utf-8") as out:
        json.dump(raw, out)
    print(f"      raw.json.gz: {len(raw)} series, {sum(map(len, raw.values()))} values")
    ports, wrong, late, spare = {}, [], [], {}
    for path in sorted(folder.glob("*.bundle.json")):
        bundle = json.loads(path.read_text(encoding="utf-8"))
        name = path.name.removesuffix(".bundle.json")
        ports[name] = port_counters(bundle)
        if [k["link_id"] for k in bundle["links"]] != plan["evidence_links"]:
            wrong.append(name)
        opened, built = unix(bundle["incident"]["opened_at"]), unix(bundle["windows"]["incident"]["end"])
        run = next((r for r in log["runs"] if unix(r["start"]) <= opened <= unix(r["end"])), None)
        if run and run["scenario_id"] not in spare:         # only the first incident of a run is scored
            spare[run["scenario_id"]] = unix(run["end"]) - built
            if spare[run["scenario_id"]] < 0:
                late.append(f"{name} ({run['scenario_id']}, {-spare[run['scenario_id']]:.1f} s)")
    (folder / "ports.json").write_text(json.dumps(ports), encoding="utf-8")
    good &= verdict(not wrong, f"{len(ports)} bundles hold exactly {', '.join(plan['evidence_links'])}" if not wrong else f"other links than expected in {wrong}")
    good &= verdict(not late, ("no incident during a fault" if not spare else
                    f"the fault was still there when the evidence was built, with {min(spare.values()):.0f} s or more to spare") if not late
                    else f"evidence built after the fault had ended: {late}")
    return good


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    sys.exit(0 if main(sys.argv[1], pathlib.Path(sys.argv[2])) else 1)
