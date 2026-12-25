"""Keeps the raw one-second values of a part, and checks that none are missing.

    python3 pilot/record.py <batch folder>

Reads fault_log.json in the folder. Writes raw.json.gz: every network, probe and processor series of the whole part, second by
second, so that less data can be tried later without new faults. Prints how full the series were in the quiet time before
each fault.
"""
import gzip
import json
import pathlib
import sys
import urllib.parse
import urllib.request
from datetime import datetime

PROMETHEUS = "http://localhost:9090"
SERIES = ("probe_success", "probe_duration_seconds", 'probe_icmp_duration_seconds{phase="rtt"}', 'probe_dns_duration_seconds{phase="request"}',
          'node_network_receive_bytes_total{device=~"eth.*"}', 'node_network_transmit_bytes_total{device=~"eth.*"}',
          'node_qdisc_drops_total{device=~"eth.*"}', 'container_cpu_usage_seconds_total{name!=""}')
QUIET_S = 400       # of the 420 s before each fault
CHUNK_S = 3600


def ask(path, **query):
    with urllib.request.urlopen(f"{PROMETHEUS}/api/v1/{path}?" + urllib.parse.urlencode(query), timeout=120) as reply:
        return json.load(reply)["data"]["result"]


def main(folder):
    log = json.loads((folder / "fault_log.json").read_text(encoding="utf-8"))
    unix = lambda text: datetime.fromisoformat(text.replace("Z", "+00:00")).timestamp()  # noqa: E731
    lowest = []
    for run in log["runs"]:
        for name in ("probe_success", 'node_network_receive_bytes_total{device="eth0"}'):
            for s in ask("query", query=f"count_over_time({name}[{QUIET_S}s])", time=unix(run["start"])):
                # Series that are read only every 15 s are left out.
                if float(s["value"][1]) > QUIET_S / 5:
                    lowest.append((float(s["value"][1]) / QUIET_S, run["scenario_id"], s["metric"].get("src_if") or s["metric"].get("node") or s["metric"].get("job")))
    lowest.sort(key=lambda x: x[0])
    print(f"one-second values in the quiet time: {100 * sum(x[0] for x in lowest) / len(lowest):.2f} % there on average; the emptiest: "
          + ", ".join(f"{100 * share:.1f} % ({who}, before {sid})" for share, sid, who in lowest[:3]))
    begin, end = unix(log["runs"][0]["start"]) - 420, unix(log["runs"][-1]["end"]) + 120
    raw = {}
    for name in SERIES:
        at = begin
        while at < end:
            for s in ask("query_range", query=name, start=at, end=min(at + CHUNK_S - 1, end), step=1):
                key = json.dumps({"name": name, **s["metric"]}, sort_keys=True)
                raw.setdefault(key, []).extend([int(t), v] for t, v in s["values"])
            at += CHUNK_S
    with gzip.open(folder / "raw.json.gz", "wt", encoding="utf-8") as out:
        json.dump(raw, out)
    print(f"raw.json.gz: {len(raw)} series, {sum(map(len, raw.values()))} values")


if __name__ == "__main__":
    main(pathlib.Path(sys.argv[1]))
