"""What would the engine say with less data? Hides data from the stored evidence and asks two engines: the one of this checkout,
which gave the live answers, and the one of Phase 2 before the three changes. Both see exactly the same evidence.

    python3 study/levels.py <out.json> <folder of one batch> [<folder> ...]

A folder is named <network>-round-<number> and holds what the workflow kept of ten runs on that network. Nothing is measured again: every level is the evidence of
the live run with some values taken out, so all levels see the same faults.

    1           everything
    2           no pings from the routers
    3           no pings from the routers, and port counters only every 30 s
    4           application and host data only: no pings and no port counters
    1-clean     everything but the trace of our own fault tool (side check, see `without_trace`)
    ports       port counters every second and nothing else (side check)
    ports-30    port counters every 30 s and nothing else (side check)
    silent-75, silent-50, silent-25    only this share of the routers reports pings and counters; drawn 10 times for each run

The service checks (the uptime check of the client and the DNS check) stay at every level, except in the side checks: they
belong to the service, not to the routers. Every level but 1 is also without the trace. Each level comes in two forms: `delivered`, where the hidden pings are there but
marked as missing, which is what PathLens would see, and `left out`, where the evidence has no such pings at all.

Both engines run from their source, in the .NET image that also builds the back-end (docker). First check: with nothing hidden,
the engine of this checkout must repeat every answer that PathLens gave live. If one differs, nothing is written.
"""
import copy
import json
import pathlib
import random
import re
import subprocess
import sys
import tempfile

from networks import ROOT, Network
from record import unix

sys.path[:0] = [str(ROOT / "scripts"), str(ROOT / "scripts/evaluation")]
import biggest_change  # noqa: E402

HIDDEN = {"baseline": None, "current": None, "max": None, "status": "no_data"}
SHARES = (75, 50, 25)
DRAWS = 10
SLOW_S = 30
FORMS = ("delivered", "left out")
BEFORE = "989d5ad"      # main at the end of Phase 2: rules.json 0.2.0


# ---------------------------------------------------------------- taking data out

def without_pings(bundle, net, silent=None):
    """Hides the pings that start at the silent routers, or all of them."""
    gone = lambda port: silent is None or port.split(":")[0] in silent  # noqa: E731
    for probe in (p for k in bundle["links"] for p in k["probes"] if gone(p["src_if"])):
        probe.update(loss_pct=HIDDEN, latency_ms=HIDDEN)
    # "Does this node answer?" is worked out from the pings of its neighbours. With no such ping left, nobody knows.
    for node in bundle["nodes"]:
        if all(gone(net.far(p["id"])) for p in net.of_node[node["node_id"]]):
            node["reachability"] = {"status": "unknown", "reasons": ["no_probe_data"]}


def without_trace(bundle, port):
    """Loss and delay are made with a queue of their own on the broken port, and Linux counts the packets that it drops.

    A real cable that loses packets does not tell the router about it. PathLens reads one of the port's queues, so in some
    runs this count is in the evidence and points at the right link. Here the broken port has no more drops than before.
    """
    for link in bundle["links"]:
        drops = link["qdisc_drops_per_s"]
        if link["measured_at"] == port and drops["status"] == "ok":
            link["qdisc_drops_per_s"] = {**drops, "current": drops["baseline"], "max": drops["baseline"]}


def port_with_a_trace(bundle, log):
    """The port of the loss or delay fault that was on when the incident opened, or None."""
    opened = unix(bundle["incident"]["opened_at"])
    return next((r["target"] for r in log["runs"] if r["fault_type"] in ("link_loss", "link_delay")
                 and unix(r["start"]) <= opened <= unix(r["end"]) + 60), None)


def without_counters(bundle, silent=None):
    for link in bundle["links"]:
        if silent is None or link["measured_at"].split(":")[0] in silent:
            link["qdisc_drops_per_s"] = HIDDEN
            for direction in link["utilisation"]:
                direction["util_pct"] = HIDDEN


def readings(samples, times):
    """[(time, increase per second since the reading before)]: what a collector sees that reads the counter at these times."""
    seen, i = [], 0
    for t in times:
        while i < len(samples) and samples[i][0] <= t:
            i += 1
        if i and t - samples[i - 1][0] <= 5:        # nothing for 5 s: this reading failed
            seen.append(samples[i - 1])
    # A counter that went back started again at 0.
    return [(b[0], (b[1] - a[1] if b[1] >= a[1] else b[1]) / (b[0] - a[0])) for a, b in zip(seen, seen[1:]) if b[0] > a[0]]


def signal(samples, times, windows, scale):
    """The three numbers of the evidence, from the readings of each window."""
    rates = [(t, scale * r) for t, r in readings(samples, times)]
    inside = {name: [r for t, r in rates if unix(w["start"]) <= t <= unix(w["end"])] for name, w in windows.items()}
    before, now = inside["baseline"], inside["incident"]
    if not before or not now:
        return HIDDEN
    return {"baseline": round(sum(before) / len(before), 3), "current": round(sum(now) / len(now), 3), "max": round(max(now), 3), "status": "ok"}


def slower_counters(bundle, ports, every_s, first, port=None):
    """Works the port values out again from readings every `every_s` seconds; `first` moves the clock of the collector.

    `port` keeps its drops: it had two queues, one after the other, so there is no single counter to read (`without_trace`).
    """
    begin, end = unix(bundle["windows"]["baseline"]["start"]) - every_s, unix(bundle["windows"]["incident"]["end"])
    times = [begin + first + every_s * i for i in range(int((end - begin - first) / every_s) + 1)]
    for link in bundle["links"]:
        counters, percent = ports[link["measured_at"]], 8 * 100 / (link["capacity_mbps"] * 1e6)
        for direction, name in zip(link["utilisation"], ("tx", "rx")):
            direction["util_pct"] = signal(counters[name], times, bundle["windows"], percent)
        if link["measured_at"] != port:
            link["qdisc_drops_per_s"] = signal(counters["drops"], times, bundle["windows"], 1)


def without_service(bundle):
    """Only the ports are left: no calls, no service checks, no processors."""
    nothing = {"count": 0, "error_count": 0, "p50": None, "p95": None, "max": None}
    for name in ("client_ms", "server_ms", "outside_db_ms"):
        bundle["db_calls"][name] = {"baseline": nothing, "current": nothing}
    for check, names in (("http_uptime", ("success_pct", "duration_ms")), ("dns", ("success_pct", "lookup_ms"))):
        bundle["service_probes"][check].update(dict.fromkeys(names, HIDDEN))
    for node in bundle["nodes"]:
        node.update(cpu_pct=HIDDEN, container_up=HIDDEN)


def left_out(bundle):
    for link in bundle["links"]:
        link["probes"] = [p for p in link["probes"] if p["latency_ms"]["status"] == "ok" or p["loss_pct"]["status"] == "ok"]


def variants(bundle, net, ports, seed, port=None):
    """{(level, form, draw): evidence} for one incident. `port` has the trace of our fault tool."""
    out = {("1", "delivered", 0): bundle}
    first = random.Random(f"clock {seed}").uniform(0, SLOW_S)

    def add(level, draw, *steps):
        changed = copy.deepcopy(bundle)
        without_trace(changed, port)
        for step in steps:
            step(changed)
        out[level, FORMS[0], draw] = changed
        out[level, FORMS[1], draw] = copy.deepcopy(changed)
        left_out(out[level, FORMS[1], draw])

    def no_pings(b):
        without_pings(b, net)

    def every_30_s(b):
        slower_counters(b, ports, SLOW_S, first, port)

    add("1-clean", 0)
    add("2", 0, no_pings)
    add("3", 0, no_pings, every_30_s)
    add("4", 0, no_pings, without_counters)
    add("ports", 0, no_pings, without_service)
    add("ports-30", 0, no_pings, every_30_s, without_service)
    for share in SHARES:
        for draw in range(DRAWS):
            silent = set(random.Random(f"silent {seed} {share} {draw}").sample(net.routers, len(net.routers) - round(len(net.routers) * share / 100)))
            add(f"silent-{share}", draw, lambda b, s=silent: without_pings(b, net, s), lambda b, s=silent: without_counters(b, s))
    return out


# ---------------------------------------------------------------- asking the engine

def ask_engine(source, lines_file, answers_file):
    """`source` holds the folder backend/ of the engine to ask."""
    image = re.search(r"^FROM (\S*dotnet/sdk\S*)", (ROOT / "backend/Dockerfile").read_text(encoding="utf-8"), re.M)[1]
    folder = lines_file.parent
    # The sources are copied, so the checkout gets no build output.
    subprocess.run(["docker", "run", "--rm", "--network", "none", "-v", f"{source}:/engine:ro", "-v", f"{ROOT}/study/replay:/replay:ro", "-v", f"{folder}:/work", image, "sh", "-ec",
                    "mkdir -p /src/study && cp -r /engine/backend /src/ && cp -r /replay /src/study/ && cd /src/study/replay && "
                    f"dotnet run -c Release -- /src/backend/config/rules.json /work/{lines_file.name} /work/{answers_file.name}"], check=True)


def main(argv):
    if len(argv) < 3:
        sys.exit(__doc__)
    rows, live = [], {}
    with tempfile.TemporaryDirectory(dir=ROOT / "study") as work:
        lines_file = pathlib.Path(work) / "bundles.jsonl"
        with open(lines_file, "w", encoding="utf-8") as lines:
            for folder in map(pathlib.Path, argv[2:]):
                net = Network.load(folder.name.rsplit("-round-", 1)[0])
                ports = json.loads((folder / "ports.json").read_text(encoding="utf-8"))
                log = json.loads((folder / "fault_log.json").read_text(encoding="utf-8"))
                for path in sorted(folder.glob("*.bundle.json")):
                    name = path.name.removesuffix(".bundle.json")
                    bundle = json.loads(path.read_text(encoding="utf-8"))
                    live[folder.name, name] = json.loads((folder / f"{name}.rules.json").read_text(encoding="utf-8"))["result"]["suspects"]
                    everything = variants(bundle, net, ports[name], f"{folder.name} {name}", port_with_a_trace(bundle, log))
                    for (level, form, draw), changed in everything.items():
                        lines.write(json.dumps(changed) + "\n")
                        rows.append({"batch": folder.name, "incident": name, "level": level, "form": form, "draw": draw,
                                     "simple": first_of(biggest_change.analyze(changed)["suspects"])})
        old = pathlib.Path(work) / "before"
        old.mkdir()
        archive = subprocess.run(["git", "archive", BEFORE, "backend"], cwd=ROOT, capture_output=True, check=True).stdout
        subprocess.run(["tar", "-x", "-C", str(old)], input=archive, check=True)
        said = {}
        for name, source in (("rules", ROOT), ("before", old)):
            answers_file = pathlib.Path(work) / f"{name}.jsonl"
            ask_engine(source, lines_file, answers_file)
            with open(answers_file, encoding="utf-8") as answers:
                said[name] = [json.loads(line) for line in answers]
            if len(said[name]) != len(rows):
                sys.exit(f"The engine ({name}) did not answer every line")
    other = []
    for row, suspects, before in zip(rows, said["rules"], said["before"]):
        row["rules"], row["before"] = first_of(suspects, two=True), first_of(before)
        if row["level"] == "1" and suspects != [{k: s[k] for k in ("kind", "id", "confidence")} for s in live[row["batch"], row["incident"]]]:
            other.append((row["batch"], row["incident"]))
    if other:
        sys.exit(f"With nothing hidden, the engine says something else than it did live: {other}")
    print(f"PASS  with nothing hidden, the engine repeats all {len(live)} live answers; {len(rows)} variants answered")
    pathlib.Path(argv[1]).write_text("[\n" + ",\n".join(json.dumps(r) for r in rows) + "\n]\n", encoding="utf-8")


def first_of(suspects, two=False):
    """The part that an answer names. With `two`, two parts with the same confidence are one answer that names both (`also`).

    Only the new engine says in its answer that it cannot tell two parts apart. The others are scored as in the first round.
    """
    if not suspects:
        return None
    first = {k: suspects[0][k] for k in ("kind", "id", "confidence")}
    if two and len(suspects) > 1 and suspects[1]["confidence"] == first["confidence"]:
        first["also"] = {k: suspects[1][k] for k in ("kind", "id")}
    return first


if __name__ == "__main__":
    main(sys.argv)
