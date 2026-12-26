"""Where the right answers are lost and won in the second round, from the stored evidence of the 12 new networks:

    python3 -I study/results/new/causes.py

Written after the test, to explain its result. It changes no answer and no score.
"""
import collections
import datetime
import gzip
import json
import math
import pathlib
import tarfile

HERE = pathlib.Path(__file__).resolve().parent
ENGINES = {"rules": "new engine", "before": "engine of Phase 2", "simple": "simple comparison"}


def stored(batch, name):
    with tarfile.open(HERE / f"{batch}.tar.xz") as files:
        return json.load(files.extractfile(next(m for m in files if m.name.endswith(name))))


def seconds(text):
    return datetime.datetime.fromisoformat(text.replace("Z", "+00:00")).timestamp()


def pings(link):
    """(before, rise) of the ping time over a link in ms, for the ping that rose most."""
    times = [p["latency_ms"] for p in link["probes"]]
    times = [(t["baseline"], t["current"] - t["baseline"]) for t in times if None not in (t.get("current"), t.get("baseline"))]
    return max(times, key=lambda t: t[1], default=(math.nan, math.nan))


def broken_link(run):
    return next(k for k in stored(run["batch"], f"{run['incident']}.bundle.json")["links"] if k["link_id"] == run["expected"]["id"])


def place(run):
    return "" if run["group"] != "link" else " on a link that only DNS uses" if run["dns_only"] else " on a link of the calls"


def main():
    runs = [r for r in json.loads((HERE / "results.json").read_text(encoding="utf-8")) if r["expected"]]
    noticed = [r for r in runs if r["incident"]]

    print("Faults that the new engine did not get right, with everything visible")
    for r in runs:
        if r["incident"] and r["answers"]["1/delivered/0"]["outcome"]["rules"] == "right":
            continue
        why = "no incident opened"
        if r["incident"]:
            run = next(x for x in stored(r["batch"], "fault_log.json")["runs"] if x["scenario_id"] == r["scenario"])
            built = seconds(stored(r["batch"], f"{r['incident']}.bundle.json")["windows"]["incident"]["end"])
            why = f"noticed after {r['detection_s']:.0f} s, evidence built {built - seconds(run['end']):.0f} s after the repair"
        print(f"  {r['network']:13} {r['fault']}{place(r)}: {why}")

    print("\nWeak delay (15 ms): the ping time on the broken link. The new limit is 5 ms and half of the time before, the old one 20 ms.")
    for r in (r for r in noticed if r["fault"] == "delay-weak"):
        before, rise = pings(broken_link(r))
        print(f"  {r['network']:13} {r['expected']['id']}  before {before:5.2f} ms, rise {rise:5.1f} ms")

    print("\n200 ms delay on a link that only DNS uses, and a slow DNS program: the pings over the server's own link")
    for r in sorted((r for r in noticed if r["fault"] == "dns-slow" or r["fault"] == "delay-strong" and r["dns_only"]), key=lambda r: r["fault"]):
        bundle = stored(r["batch"], f"{r['incident']}.bundle.json")
        slow = ", ".join(f"{k['link_id']} +{pings(k)[1]:.0f} ms" for k in bundle["links"] if pings(k)[1] >= 5) or "none"
        named = {name: (r["answers"]["1/delivered/0"][kind] or {}).get("id") for kind, name in ENGINES.items()}
        print(f"  {r['network']:13} broken: {r['expected']['id']:4} slow links: {slow:12} DNS lookup {bundle['service_probes']['dns']['lookup_ms']['current']:4.0f} ms  named: {named}")

    print("\nWithout router pings (level 2). The engine of Phase 2 gets the evidence with the missing pings left out.")
    count = collections.defaultdict(collections.Counter)
    for r in noticed:
        count[r["fault"] + place(r)]["new: " + r["answers"]["2/delivered/0"]["outcome"]["rules"]] += 1
        count[r["fault"] + place(r)]["Phase 2: " + r["answers"]["2/left out/0"]["outcome"]["before"]] += 1
    for fault, outcomes in sorted(count.items()):
        print(f"  {fault:46} {', '.join(f'{k} {v}' for k, v in sorted(outcomes.items()))}")

    print("\nWrong answers of the new engine with silent routers, over 10 draws for each fault")
    answers = {(x["batch"], x["incident"], x["level"], x["form"], x["draw"]): x["rules"] for x in json.loads(gzip.open(HERE / "levels.json.gz").read())}
    for level in ("silent-75", "silent-50", "silent-25"):
        wrong = collections.Counter()
        for r in noticed:
            for key, answer in r["answers"].items():
                name, form, draw = key.split("/")
                if name == level and form == "delivered" and answer["outcome"]["rules"] == "wrong":
                    named = answers[r["batch"], r["incident"], level, form, int(draw)]
                    wrong[f"{r['fault']}{place(r)}, named: {named['id'] if isinstance(named, dict) else named}"] += 1
        print(f"  {level}: {sum(wrong.values())} of {10 * len(noticed)} answers")
        for text, number in sorted(wrong.items()):
            print(f"    {number} x {text}")


if __name__ == "__main__":
    main()
