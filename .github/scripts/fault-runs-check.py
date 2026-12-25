"""NW-14: did each run of a fault log give the expected signals of its scenario (scenario-catalogue.json)?

Reads the fault log and Prometheus on the running lab, prints the signals before and during every run
and checks the ones that define the fault. "before" is the 30 s before the start, "during" the run
without its first 5 s, so that rates and new connections do not mix the two. The queue's drops count from
the start: a steady TCP flow drops packets only while it speeds up.
Not checked here: server_ms and outside_db_ms (they come from traces, and the "Full stack" CI job checks them).
Usage: python3 -I fault-runs-check.py <fault_log.json>   (PROMETHEUS_URL, default http://localhost:9090)
Exit code 0 only if every run is completed and passes.
"""
import json
import os
import sys
import urllib.parse
import urllib.request
from datetime import datetime

PROMETHEUS = os.environ.get("PROMETHEUS_URL", "http://localhost:9090")
BEFORE_S, SETTLE_S = 30, 5
UPTIME = '{job="uptime_checkout"}'
failed = 0


def values(promql, start, end):
    """One value per second of a single series, between two Unix times."""
    params = urllib.parse.urlencode({"query": promql, "start": start, "end": end, "step": 1})
    with urllib.request.urlopen(f"{PROMETHEUS}/api/v1/query_range?{params}", timeout=30) as resp:
        result = json.load(resp)["data"]["result"]
    if len(result) != 1:
        raise SystemExit(f"{promql}: {len(result)} series, expected 1")
    return [float(v) for _, v in result[0]["values"]]


def mean(numbers):
    return sum(numbers) / len(numbers)


def signals(run):
    cpu = 'rate(container_cpu_usage_seconds_total{{job="cadvisor-fast",name="{}"}}[5s]) * 100'
    queries = {
        "uptime ok %": f"probe_success{UPTIME} * 100",
        "uptime ms": f"probe_duration_seconds{UPTIME} * 1000",
        "dns ok %": 'probe_success{job="dns_lookup"} * 100',
        "dns ms": 'probe_duration_seconds{job="dns_lookup"} * 1000',
        "checkout cpu %": cpu.format("checkout"),
        "database cpu %": cpu.format("database"),
    }
    # The target's own link, or L2, L3 and L4 when the fault is not on a link: they must stay normal.
    for interface in [run["target"]] if run["target_link"] else ["R1:eth0", "R1:eth1", "R1:eth2"]:
        node, device = interface.split(":")
        queries[f"{interface} probe ok %"] = f'probe_success{{job="blackbox-icmp",src_if="{interface}"}} * 100'
        queries[f"{interface} rtt ms"] = f'probe_icmp_duration_seconds{{job="blackbox-icmp",phase="rtt",src_if="{interface}"}} * 1000'
        if run["target_link"]:
            port = f'{{job="node-exporter-fast",node="{node}",device="{device}"}}'
            # irate: from one second to the next, so a 2 s burst shows. L2 and L3 are 10 Mbit (topology.yaml).
            queries[f"{interface} util %"] = f"irate(node_network_transmit_bytes_total{port}[3s]) * 8 / 10e6 * 100"
            queries[f"{interface} drops/s"] = f"sum(rate(node_qdisc_drops_total{port}[3s]))"
    return queries


def expectations(run, before, during):
    """(passed, what) for the signals that define this fault type."""
    target, fault = run["target"], run["fault_type"]
    ok, uptime = during["uptime ok %"], during["uptime ms"]
    slow = (mean(uptime) >= 3 * mean(before["uptime ms"]), "checkout is at least 3 times slower")
    if not run["target_link"]:
        for interface in ("R1:eth0", "R1:eth1", "R1:eth2"):
            # Delay and loss on dns:eth0 show on the probe of its link (L4) too: see the variant's notes.
            if run["variant"] != "delay" or interface != "R1:eth2":
                yield mean(during[f"{interface} probe ok %"]) == 100, f"{interface}: no probe lost"
                yield mean(during[f"{interface} rtt ms"]) < 5, f"{interface}: normal round trip"
    if fault == "link_loss":
        yield 0 < mean(during[f"{target} probe ok %"]) < 100, "the link's probe loses some packets"
    elif fault == "link_delay":
        yield min(during[f"{target} rtt ms"]) >= run["parameters"]["delay_ms"], "every round trip on the link has the delay"
        yield slow
    elif fault == "link_congestion":
        yield mean(during[f"{target} util %"]) >= 80, "the link is at least 80 % full"
        yield max(during[f"{target} drops/s"]) > 0, "the queue drops packets"
    elif fault == "link_down":
        yield max(during[f"{target} probe ok %"]) == 0, "the link's probe always fails"
        yield max(ok) == 0, "checkout never answers"
    elif fault == "dns_failure" and run["variant"] == "stop":
        yield max(during["dns ok %"]) == 0, "the DNS probe always fails"
        yield max(ok) == 0, "checkout never answers"
    elif fault == "dns_failure" and run["variant"] == "slow_program":
        yield mean(during["dns ms"]) >= 100, "DNS answers are late"
        yield min(during["dns ok %"]) == 100, "every lookup gets an answer"
        yield slow
    elif fault == "dns_failure":
        yield min(during["dns ms"]) >= run["parameters"]["delay_ms"], "every DNS answer has the delay"
        yield min(uptime) >= run["parameters"]["delay_ms"], "every checkout request has the delay"
        yield mean(ok) >= 90, "checkout is slow, not down"
    elif fault in ("db_overload", "cpu_saturation"):
        yield mean(during[f"{target} cpu %"]) >= 40, "the container is at its 0.5 CPU limit"
        yield slow
        yield mean(ok) >= 90, "checkout is slow, not down"
    elif fault == "microburst":
        yield max(during[f"{target} util %"]) >= 80, "a burst fills the link"
        yield mean(during[f"{target} util %"]) < 50, "the mean over the run stays low"
        yield max(during[f"{target} drops/s"]) > 0, "the queue drops packets"


with open(sys.argv[1]) as file:
    runs = json.load(file)["runs"]
for run in runs:
    start, end = (datetime.fromisoformat(run[key].replace("Z", "+00:00")).timestamp() for key in ("start", "end"))
    print(f"\n{run['run_id']} {run['scenario_id']} ({run['status']}, {end - start:.0f} s)")
    before, during = {}, {}
    for name, promql in signals(run).items():
        before[name], during[name] = values(promql, start - BEFORE_S, start - 1), values(
            promql, start if name.endswith("drops/s") else start + SETTLE_S, end - 1)
        print(f"  {name:20} before {mean(before[name]):8.2f}   during mean {mean(during[name]):8.2f}"
              f"  min {min(during[name]):8.2f}  max {max(during[name]):8.2f}")
    checks = [(run["status"] == "completed", "the run completed"), *expectations(run, before, during)]
    for passed, what in checks:
        failed += not passed
        print(("  PASS  " if passed else "  FAIL  ") + what)

print(f"\n{len(runs)} runs, " + (f"{failed} checks failed" if failed else "every one gave its expected signals"))
sys.exit(1 if failed or not runs else 0)
