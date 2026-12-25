"""The independent witness: looks at the Linux kernel itself and writes down what is broken, and where.

    sudo python3 study/witness.py watch  <witness.jsonl>
    python3 study/witness.py check  <witness.jsonl> <fault_log.json>

`watch` runs beside the fault runs. Every 3 s it reads the queue rule and the up/down flag of every port of every node,
and the programs that run in them. It never reads the fault list or the fault log, and nothing that it reads goes to
Prometheus or to PathLens. `check` compares its notes with the fault log afterwards: during a run exactly the logged
fault must be there, and between the runs nothing.
"""
import json
import os
import pathlib
import re
import subprocess
import sys
import time
from datetime import datetime, timezone

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[1]
EVERY_S = 3
EDGE_S = 5          # a command needs a moment to start and to stop, so the edges of a run are not judged
LONGEST_GAP_S = 15
COLLECTORS = ("blackbox_export", "node_exporter")    # the kernel cuts a program name after 15 characters


def topology():
    return yaml.safe_load((ROOT / "lab/topology.yaml").read_text())


def run(*command):
    return subprocess.run(command, capture_output=True, text=True, timeout=20).stdout


def programs(networks):
    """(node, program name, command line, start time) of every program inside a node's network."""
    for folder in pathlib.Path("/proc").glob("[0-9]*"):
        try:
            node = networks.get(os.readlink(folder / "ns/net"))
            if node:
                stat = (folder / "stat").read_text().rsplit(")", 1)[1].split()
                yield node, (folder / "comm").read_text().strip(), (folder / "cmdline").read_text().replace("\0", " "), stat[19]
        except OSError:
            continue        # it ended while we looked


def look(nodes, pids, networks, started):
    """Everything that is not normal right now, as [kind, place, detail]."""
    seen = []
    for node in nodes:
        text = run("nsenter", "-t", pids[node["id"]], "-m", "-n", "sh", "-c", "tc qdisc show; ip -o link")
        if "qdisc" not in text or ": lo:" not in text:
            raise SystemExit(f"Cannot read the ports of {node['id']}")
        for port in node["interfaces"]:
            name = port["id"].split(":")[1]
            rule = re.search(rf"^qdisc (\w+) \S+ dev {name} root(.*)$", text, re.M)
            flags = re.search(rf"^\d+: {name}@?\S*: <([^>]*)>", text, re.M)
            if not flags or "UP" not in flags[1].split(","):
                seen.append(["port down", port["id"], ""])
            if not rule or rule[1] != "tbf":
                detail = re.search(r"(delay|loss) (\S+)", rule[2]) if rule else None
                seen.append(["port rule", port["id"], f"{detail[1]} {detail[2]}" if detail else rule[0] if rule else "none"])
    count, running = {}, set()
    for node, name, line, start in programs(networks):
        running.add((node, name))
        key = None
        if name == "sh" and "pkill -STOP -x dnsmasq" in line:
            key = ("dns program slowed", node, "")
        elif name == "iperf3" and " -c " in line:
            key = ("iperf3", node, line.split(" -c ")[1].split()[0])
        elif name == "sh" and "while :" in line and "seq" not in line:
            key = ("busy loops", node, "")
        elif name == "psql" and "generate_series" in line:
            key = ("heavy queries", node, "")
        elif name == "sh" and "seq" in line and "/checkout" in line:      # client-load has no seq
            key = ("extra requests", node, "")
        elif name in COLLECTORS and started.setdefault((node, name), start) != start:
            started[node, name] = start
            key = ("collector restarted", node, name)
        if key:
            count[key] = count.get(key, 0) + 1
    seen += [list(key) for key in count]
    if ("dns", "dnsmasq") not in running:
        seen.append(["dns server stopped", "dns", ""])
    return seen


def processor():
    values = [int(v) for v in pathlib.Path("/proc/stat").read_text().split("\n", 1)[0].split()[1:9]]
    return sum(values), values[3] + values[4]


def watch(path):
    nodes = topology()["nodes"]
    pids = {n["id"]: run("docker", "inspect", "-f", "{{.State.Pid}}", f"pathlens-{n['id'].lower()}").strip() for n in nodes}
    networks = {os.readlink(f"/proc/{pid}/ns/net"): node for node, pid in pids.items()}
    started, before = {}, processor()
    with open(path, "a", buffering=1, encoding="utf-8") as out:
        while True:
            begun = time.time()
            try:
                seen = look(nodes, pids, networks, started)
            except subprocess.TimeoutExpired:
                continue        # `check` reports the gap
            now = processor()
            busy = 100 * (1 - (now[1] - before[1]) / max(now[0] - before[0], 1))
            before = now
            out.write(json.dumps({"t": round(begun, 1), "seen": seen, "cpu_pct": round(busy, 1)}) + "\n")
            time.sleep(max(0.0, EVERY_S - (time.time() - begun)))


def expected(run_, far):
    """What the witness must see during a run, from the fault log alone."""
    kind, target, p = run_["fault_type"], run_["target"], run_["parameters"]
    node = target.split(":")[0]
    return {
        "link_delay": lambda: [["port rule", target, f"delay {p['delay_ms']:g}ms"]],
        "link_loss": lambda: [["port rule", target, f"loss {p['loss_pct']:g}%"]],
        "link_down": lambda: [["port down", target, ""]],
        "link_congestion": lambda: [["iperf3", node, far[target]]],
        "dns_failure": lambda: {"stop": [["dns server stopped", "dns", ""]], "slow_program": [["dns program slowed", "dns", ""]],
                                "delay": [["port rule", "dns:eth0", f"delay {p.get('delay_ms', 0):g}ms"]]}[run_["variant"]],
        "db_overload": lambda: [["heavy queries", "database", ""]],
        "cpu_saturation": lambda: [["busy loops", "checkout", ""]],
        "none_double_traffic": lambda: [["extra requests", "client", ""]],
        "none_collector_restart": lambda: [["collector restarted", node, name] for name in COLLECTORS],
    }[kind]()


def check(notes, log):
    """(lines for people, everything agrees)."""
    document = topology()
    address = {i["id"]: i["ip"] for n in document["nodes"] for i in n["interfaces"]}
    far = {}
    for link in document["links"]:
        far[link["a"]], far[link["b"]] = address[link["b"]], address[link["a"]]
    unix = lambda text: datetime.fromisoformat(text.replace("Z", "+00:00")).timestamp()  # noqa: E731
    lines, agreed, claimed = [], True, set()
    for r in log["runs"]:
        start, end = unix(r["start"]), unix(r["end"])
        claimed |= {i for i, n in enumerate(notes) if start - 1 <= n["t"] <= end + EDGE_S}
        inside = [n["seen"] for n in notes if start + EDGE_S <= n["t"] <= end - EDGE_S]
        want = expected(r, far)
        if r["fault_type"] == "none_collector_restart":     # there and gone again within the run
            whole = [n["seen"] for n in notes if start <= n["t"] <= end]
            there = all(any(w in s for s in whole) for w in want)
        else:
            there = bool(inside) and all(all(w in s for w in want) for s in inside)
        others = sorted({" ".join(x) for s in inside for x in s if x not in want})
        # A port that is down keeps its rule; a restarted collector is a new program only once.
        ok = there and not others
        agreed &= ok
        lines.append(f"{'AGREES' if ok else 'DIFFERS':8} {r['scenario_id']:18} {len(inside):3} looks, "
                     f"{'saw ' + '; '.join(' '.join(w).strip() for w in want) if there else 'did not see ' + str(want)}"
                     + (f"; ALSO {others}" if others else ""))
    between = [n for i, n in enumerate(notes) if i not in claimed]
    strange = [n for n in between if n["seen"]]
    agreed &= not strange
    lines.append(f"{'AGREES' if not strange else 'DIFFERS':8} between the runs   {len(between):3} looks, {len(strange)} with something broken"
                 + "".join(f"\n         {datetime.fromtimestamp(n['t'], timezone.utc):%H:%M:%S} {n['seen']}" for n in strange[:10]))
    gap = max(b["t"] - a["t"] for a, b in zip(notes, notes[1:]))
    agreed &= gap <= LONGEST_GAP_S
    lines.append(f"{'AGREES' if gap <= LONGEST_GAP_S else 'DIFFERS':8} no blind time       the longest time between two looks is {gap:.0f} s")
    busy = sorted(n["cpu_pct"] for n in notes)
    lines.append(f"machine: processor {busy[len(busy) // 2]:.0f} % busy in the middle, {busy[int(len(busy) * .99)]:.0f} % at the 99th percentile")
    return lines, agreed


if __name__ == "__main__":
    if sys.argv[1:2] == ["watch"] and len(sys.argv) == 3:
        watch(sys.argv[2])
    elif sys.argv[1:2] == ["check"] and len(sys.argv) == 4:
        with open(sys.argv[2], encoding="utf-8") as f:
            entries = [json.loads(line) for line in f if line.endswith("\n")]
        text, fine = check(entries, json.loads(pathlib.Path(sys.argv[3]).read_text(encoding="utf-8")))
        print("\n".join(text))
        sys.exit(0 if fine else 1)
    else:
        sys.exit(__doc__)
