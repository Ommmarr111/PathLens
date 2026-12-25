"""Builds every table of the study from the stored evidence, answers and fault logs.

    python3 study/score.py <output folder> <levels.json> <folder of one batch> [<folder> ...]

A folder is named <network>-round-<number>. Which incident belongs to which run is decided by scripts/evaluation/evaluate.py,
as in Phase 2. Round 1 gives the scores; a second round only answers whether the first one can be repeated.

A run does not count when the independent witness saw something else than the fault log says, or when the fault runner did not
complete it. A whole batch does not count when the lab check, the independence check or the witness's look at the quiet time
failed, or when one-second values are missing. Such runs are listed, and repeated in a batch named <network>-round-1b; the
first valid run of a scenario counts. This is decided without looking at the answers.

Second round (study/ROUND-2.md): the engine with the three changes (`rules`) gave the live answers. The engine of Phase 2 (`before`)
and the simple comparison (`simple`) answer the same evidence afterwards, in levels.py.

Writes results.json (one line per run) and results.md.
"""
import collections
import json
import math
import pathlib
import re
import sys

import faults
import lab
from levels import first_of
from networks import ROOT, Network

sys.path[:0] = [str(ROOT / "scripts"), str(ROOT / "scripts/evaluation")]
import ai_contracts  # noqa: E402
import evaluate  # noqa: E402

KINDS = ("rules", "before", "simple")
TITLES = ("New engine", "Engine of Phase 2", "Simple comparison")
T_95 = {1: 12.706, 2: 4.303, 3: 3.182, 11: 2.201}         # Student's t, for the range over the networks
LEVELS = (
    ("1", "Everything"), ("2", "No router pings"), ("3", "No router pings, port counters every 30 s"), ("4", "Application and host data only"),
    ("silent-75", "75 % of the routers report"), ("silent-50", "50 % of the routers report"), ("silent-25", "25 % of the routers report"),
    ("1-clean", "Side check: everything but the trace of our own fault tool"), ("ports", "Side check: port counters alone"), ("ports-30", "Side check: port counters alone, every 30 s"))
NAMES = ("right", "one of two", "wrong", "no answer", "not noticed")
LESS = ("2", "3", "4")


# ---------------------------------------------------------------- reading

def problems(folder):
    """(what makes the whole batch void, the scenarios whose run is void)."""
    text = {name: (folder / f"{name}.txt").read_text(encoding="utf-8") for name in ("lab-check", "independence", "witness", "record")}
    whole = [] if "LAB OK" in text["lab-check"].splitlines()[-1] else ["the lab check failed"]
    whole += ["the independence check failed"] if re.search("^FAIL", text["independence"], re.M) else []
    whole += ["one-second values are missing"] if re.search("^FAIL +one-second", text["record"], re.M) else []
    differs = re.findall(r"^DIFFERS +(.*)$", text["witness"], re.M)
    whole += [f"witness: {line}" for line in differs if line.startswith(("between the runs", "no blind time"))]
    return whole, {line.split()[0] for line in differs if not line.startswith(("between the runs", "no blind time"))}


def outcome(expected, incident, said):
    if expected is None:
        return "false alarm" if incident else "quiet, as it should be"
    if not incident:
        return "not noticed"
    if said is None:
        return "no answer"
    broken, named = (expected["kind"], expected["id"]), [(p["kind"], p["id"]) for p in (said, said.get("also")) if p]
    if len(named) == 2:         # the answer names two parts and says that it cannot tell them apart
        return "one of two" if broken in named else "wrong"
    return "right" if named == [broken] else "wrong"


def load(folders, levels):
    """(runs, void runs, batches): every run with the answers at every level."""
    v6 = json.loads(lab.committed("contracts/ai/scenario-catalogue.json"))
    said = collections.defaultdict(dict)
    for row in levels:
        said[row["batch"], row["incident"]][row["level"], row["form"], row["draw"]] = row
    runs, void, batches = {}, [], []
    for folder in sorted(map(pathlib.Path, folders), key=lambda f: f.name):
        name, number = re.fullmatch(r"(.+)-round-(\d)[a-z]?", folder.name).groups()
        net, plan = Network.load(name), evaluate.read(ROOT / "study/networks" / name / "plan.json")
        log = evaluate.read(folder / "fault_log.json")
        incidents, bundles, answers = evaluate.load_folder(folder)
        scored, between = evaluate.score_batch(log, faults.catalogue(v6, net, plan["runs"]), incidents, bundles, answers)
        whole, single = problems(folder)
        times = [(ai_contracts.parse_time(r["start"]), ai_contracts.parse_time(r["end"])) for r in log["runs"]]
        batches.append({"batch": folder.name, "round": int(number), "void": whole, "alarms_between_runs": between,
                        "quiet_hours": sum((b[0] - a[1]).total_seconds() for a, b in zip(times, times[1:])) / 3600})
        void += [{"batch": folder.name, "scenario": r["scenario_id"], "why": "the fault runner did not complete it"}
                 for r in log["runs"] if r["status"] != "completed"]
        entries = {r["scenario"]["scenario_id"]: r for r in plan["runs"]}
        for line in scored:
            sid = line["scenario_id"]
            if whole or sid in single:
                void.append({"batch": folder.name, "scenario": sid, "why": "; ".join(whole) or "the witness saw something else"})
                continue
            expected, incident = entries[sid]["expected"], line["incident_id"]
            live = answers.get(incident, {})
            run = {"batch": folder.name, "network": name, "round": int(number), "scenario": sid, "group": entries[sid]["group"],
                   "fault": re.sub(r"-l\d+$", "", sid), "dns_only": bool(expected) and expected["id"] in plan["dns_only_links"],
                   "expected": expected, "incident": incident, "detection_s": line["detection_s"], "extra_incidents": line["extra_incidents"], "answers": {}}
            if incident:
                first = {k: first_of(((live.get(k) or {}).get("result") or {}).get("suspects"), two=k == "rules") for k in KINDS}
                if expected:        # the engine of Phase 2 did not run live
                    first["before"] = said[folder.name, incident]["1", "delivered", 0]["before"]
                run["answers"]["1/delivered/0"] = {**first, "outcome": {k: outcome(expected, incident, first[k]) for k in KINDS}}
            if incident and expected:
                for key, row in said[folder.name, incident].items():
                    text = "/".join(map(str, key))
                    if key[0] == "1":
                        if any(row[k] != run["answers"][text][k] for k in KINDS):
                            raise SystemExit(f"{folder.name} {sid}: levels.json does not belong to this evidence")
                    else:
                        run["answers"][text] = {"outcome": {k: outcome(expected, incident, row[k]) for k in KINDS}}
            runs.setdefault((name, int(number), sid), run)
        missing = [sid for sid in entries if (name, int(number), sid) not in runs]
        batches[-1]["missing"] = missing
    return list(runs.values()), void, batches


# ---------------------------------------------------------------- counting

def share(runs, level, form, kind, names):
    """How much of this run's score is one of `names`: 0 or 1, or a share where the routers were drawn several times."""
    def of(run):
        if not run["incident"]:
            return float("not noticed" in names)
        found = [a["outcome"][kind] in names for key, a in run["answers"].items() if key.startswith(f"{level}/{form}/")]
        return sum(found) / len(found)
    return [(r["network"], of(r)) for r in runs]


def wilson(p, n):
    z = 1.96
    middle, half = p + z * z / (2 * n), z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n))
    return (middle - half) / (1 + z * z / n), (middle + half) / (1 + z * z / n)


def over_networks(top, bottom):
    """The range when whole networks are left out one at a time (jackknife): runs on one network resemble each other."""
    nets = [n for n in bottom if bottom[n]]
    if len(nets) - 1 not in T_95:
        return None
    a, b, k = sum(top[n] for n in nets), sum(bottom[n] for n in nets), len(nets)
    without = [(a - top[n]) / (b - bottom[n]) for n in nets]
    mean = sum(without) / k
    half = T_95[k - 1] * math.sqrt((k - 1) / k * sum((w - mean) ** 2 for w in without))
    return a / b - half, a / b + half


class Ratio:
    """Part of whole, with the wider of the two 95 % ranges."""

    def __init__(self, part, whole):
        top, bottom = collections.Counter(), collections.Counter()
        for net, value in part:
            top[net] += value
        for net, value in whole:
            bottom[net] += value
        self.part, self.whole = sum(top.values()), sum(bottom.values())
        self.p = self.part / self.whole if self.whole else None
        if self.whole:
            both = [r for r in (wilson(self.p, self.whole), over_networks(top, bottom)) if r]
            self.low, self.high = max(both, key=lambda r: r[1] - r[0])
            self.low, self.high = max(self.low, 0), min(self.high, 1)

    def __str__(self):
        if not self.whole:
            return "none"
        number = lambda v: f"{v:.0f}" if abs(v - round(v)) < 1e-9 else f"{v:.1f}"  # noqa: E731
        return f"{number(self.part)} of {number(self.whole)} ({100 * self.p:.0f} %, range {100 * self.low:.0f} to {100 * self.high:.0f} %)"


def every(runs):
    return [(r["network"], 1) for r in runs]


def right(runs, kind, level="1", form="delivered"):
    return Ratio(share(runs, level, form, kind, ("right",)), every(runs))


def with_the_cause(runs, kind, level="1", form="delivered"):
    """Of all answers, those that name the broken part, alone or as one of two."""
    return Ratio(share(runs, level, form, kind, ("right", "one of two")), share(runs, level, form, kind, ("right", "one of two", "wrong")))


def when_named(runs, kind, level="1", form="delivered"):
    return Ratio(share(runs, level, form, kind, ("right",)), share(runs, level, form, kind, ("right", "wrong")))


def coverage(runs, kind, level="1", form="delivered"):
    return Ratio(share(runs, level, form, kind, ("right", "wrong")), every([r for r in runs if r["incident"]]))


def total(runs, kind, name, level="1", form="delivered"):
    return sum(v for _, v in share(runs, level, form, kind, (name,)))


def sign_test(a, b):
    """The chance of a split at least this uneven when both are equally good (exact, two sides)."""
    n, k = a + b, min(a, b)
    return min(1.0, 2 * sum(math.comb(n, i) for i in range(k + 1)) / 2 ** n) if n else 1.0


# ---------------------------------------------------------------- the report

def number(value):
    return f"{value:.0f}" if abs(value - round(value)) < 1e-9 else f"{value:.1f}"


def report(title, runs, void, batches):
    first = [r for r in runs if r["round"] == 1]
    broken, controls = [r for r in first if r["expected"]], [r for r in first if not r["expected"]]
    noticed = [r for r in broken if r["incident"]]
    main_batches = [b for b in batches if b["round"] == 1 and not b["void"]]
    alarms, hours = [a for b in main_batches for a in b["alarms_between_runs"]], sum(b["quiet_hours"] for b in main_batches)
    false = [r for r in controls if r["incident"]]
    level = lambda name: right(broken, "rules", name)  # noqa: E731

    def better(name, kinds, before_form, names=("right",)):
        """On the same faults: how often only the one engine is right, and how often only the other."""
        mine, theirs = (share(broken, name, form, k, names) for k, form in zip(kinds, ("delivered", before_form)))
        return sum(m > t for (_, m), (_, t) in zip(mine, theirs)), sum(m < t for (_, m), (_, t) in zip(mine, theirs))
    out = [f"# {title}", "", f"Written by `study/score.py`: {len({r['network'] for r in first})} networks, {len(broken)} faults, {len(controls)} control runs. "
           "Ranges are 95 %, the wider one of two calculations: over the runs and over the networks.", ""]
    for b in batches:
        out += [f"**INCOMPLETE:** {b['batch']} has no valid run of {', '.join(b['missing'])}.", ""] if b["missing"] else []

    def mark(good):
        return "passed" if good else "**not passed**"
    more, fewer = better("1", ("rules", "before"), "delivered")
    contain, lost = better("2", ("rules", "before"), "left out", ("right", "one of two"))
    wrong = [number(total(broken, "rules", "wrong", "2")), number(total(broken, "before", "wrong", "2", "left out"))]
    marks = [
        ["Right, everything visible", "at least 80 %", level("1"), mark(level("1").p >= 0.8)],
        ["The same without the trace of our own fault tool", "at least 80 %", level("1-clean"), mark(level("1-clean").p >= 0.8)],
        ["Better than the engine of Phase 2, everything visible", "more often right, and p below 0.05", f"only the new one {more} times, only the old one {fewer} times, p = {sign_test(more, fewer):.3f}",
         mark(more > fewer and sign_test(more, fewer) < 0.05)],
        ["Better than the engine of Phase 2 without router pings, even when that one skips the gap", "the cause is named at least as often, and fewer wrong answers",
         f"only the new one {contain} times, only the old one {lost} times; wrong {wrong[0]} against {wrong[1]}", mark(contain >= lost and float(wrong[0]) < float(wrong[1]))],
        ["Level 2 beats application data alone and port counters alone", "more right than both", f"{number(level('2').part)} against {number(level('4').part)} and {number(level('ports').part)}",
         mark(level("2").part > max(level("4").part, level("ports").part))],
        ["Level 3 beats application data alone and port counters alone", "more right than both", f"{number(level('3').part)} against {number(level('4').part)} and {number(level('ports-30').part)}",
         mark(level("3").part > max(level("4").part, level("ports-30").part))]]
    for name in ("1", *LESS):
        ratio, cause = when_named(broken, "rules", name), with_the_cause(broken, "rules", name)
        marks.append([f"Right when one part is named, level {name}", "at least 90 %", f"{ratio}; coverage {coverage(broken, 'rules', name)}",
                      mark(ratio.p >= 0.9) if ratio.whole else "no answers"])
        marks.append([f"The answer holds the cause, alone or as one of two, level {name}", "at least 90 %", cause, mark(cause.p >= 0.9) if cause.whole else "no answers"])
    marks += [["False alarms in the control runs", "at most 1", f"{len(false)} in {len(controls)}", mark(len(false) <= 1)],
              ["False alarms in the quiet time", "at most 1", f"{len(alarms)} in {hours:.1f} hours", mark(len(alarms) <= 1)]]
    out += ["## Pass marks", "", *evaluate.table(["Measure", "Pass mark", "Result", ""], marks)]

    sure = {k: sum(r["answers"]["1/delivered/0"]["outcome"][k] == "wrong" and r["answers"]["1/delivered/0"][k]["confidence"] >= 0.8 for r in noticed) for k in KINDS}
    calls = [r for r in broken if not r["dns_only"]]
    seconds = sorted(r["detection_s"] for r in noticed)
    rows = [["Faults noticed", Ratio(every(noticed), every(broken)), "the same incidents", "the same incidents"],
            ["**Right, of all faults**", *(right(broken, k) for k in KINDS)],
            ["The same without the links that only DNS uses", *(right(calls, k) for k in KINDS)],
            ["Coverage: one part named, of the noticed faults", *(coverage(broken, k) for k in KINDS)],
            ["Right when one part is named", *(when_named(broken, k) for k in KINDS)],
            ["Two parts named, and one of them is the cause", *(number(total(broken, k, "one of two")) for k in KINDS)],
            ["Wrong part named", *(number(total(broken, k, "wrong")) for k in KINDS)],
            ["Right minus wrong", *(number(total(broken, k, "right") - total(broken, k, "wrong")) for k in KINDS)],
            ["Wrong with a confidence of 0.8 or more", *(sure[k] for k in KINDS)]]
    out += ["", "## Everything visible (level 1)", "", *evaluate.table(["", *TITLES], rows)]
    only = better("1", ("rules", "simple"), "delivered")
    out += ["", f"On the same faults: only the new engine is right {more} times and only that of Phase 2 {fewer} times (sign test: p = {sign_test(more, fewer):.3f}). "
            f"Only the new engine is right {only[0]} times and only the simple comparison {only[1]} times (p = {sign_test(*only):.3f}).", "",
            f"Detection took {seconds[len(seconds) // 2]:.1f} s in the middle and {seconds[-1]:.1f} s at most. "
            f"{sum(r['extra_incidents'] > 0 for r in broken)} runs had more than one incident; the first one is scored."]

    rows = []
    for name, words in LEVELS:
        side = name in ("1-clean", "ports", "ports-30")
        rows.append([name, words, right(broken, "rules", name), *(number(total(broken, "rules", n, name)) for n in NAMES[1:4]), when_named(broken, "rules", name),
                     "" if side else number(total(broken, "before", "right", name)), *(number(total(broken, "before", n, name, "delivered" if name == "1" else "left out")) for n in ("right", "wrong")),
                     *(number(total(broken, "simple", n, name)) for n in ("right", "one of two", "wrong"))])
    out += ["", "## Less data", "", f"The same {len(broken)} faults at every level; {len(broken) - len(noticed)} were not noticed and count as not right everywhere. "
            "Where routers are silent, the numbers are the average of 10 draws. The new engine and the simple comparison get the evidence as PathLens delivers it. The engine of Phase 2 refuses "
            "when every ping is missing, so it also gets the evidence with the missing pings left out.", "",
            *evaluate.table(["Level", "What the engine sees", "New: right", "New: one of two", "New: wrong", "New: no answer", "New: right when one part is named", "Phase 2 as delivered: right",
                             "Phase 2, gap left out: right", "Phase 2, gap left out: wrong", "Simple: right", "Simple: one of two", "Simple: wrong"], rows)]

    def split(title, key):
        groups = sorted({key(r) for r in broken})
        return ["", f"## {title}", "", *evaluate.table([title.removeprefix("By "), "Faults", *(f"new: {n}" for n in NAMES), "Phase 2: right", "Phase 2: wrong", "simple: right", "simple: wrong"], [
            [g, len(mine), *(number(total(mine, "rules", n)) for n in NAMES), *(number(total(mine, k, n)) for k in KINDS[1:] for n in ("right", "wrong"))]
            for g in groups for mine in [[r for r in broken if key(r) == g]]])]
    out += split("By network", lambda r: r["network"]) + split("By fault", lambda r: r["fault"])
    out += split("By place", lambda r: "host" if r["group"] == "host" else "link that only DNS uses" if r["dns_only"] else "link of the calls")

    second = {(r["network"], r["scenario"]): r for r in runs if r["round"] == 2}
    if second:
        pairs = [(r, second[r["network"], r["scenario"]]) for r in first if (r["network"], r["scenario"]) in second]

        def answer(run, kind):
            said = run["incident"] and run["answers"]["1/delivered/0"][kind]
            return (said["kind"], said["id"]) if said else None
        rows = [["Noticed or not", sum(bool(a["incident"]) == bool(b["incident"]) for a, b in pairs)],
                *([f"The same first suspect, {name}", sum(bool(a["incident"]) == bool(b["incident"]) and answer(a, k) == answer(b, k) for a, b in pairs)]
                  for k, name in zip(KINDS, TITLES) if k != "before")]
        out += ["", "## Can it be repeated?", "", *evaluate.table(["Both rounds agree on", f"Of {len(pairs)} pairs"], rows)]
        other = [f"{a['network']} {a['scenario']}: {answer(a, 'rules')} and {answer(b, 'rules')}" for a, b in pairs if answer(a, "rules") != answer(b, "rules")]
        out += ["", "Other answers of the new engine: " + "; ".join(other)] if other else []

    out += ["", "## Runs that do not count", ""]
    out += [f"- {v['batch']}, {v['scenario']}: {v['why']}" for v in void] or ["None."]

    def text(run, kind):
        said = run["incident"] and run["answers"]["1/delivered/0"][kind]
        return f"{said['id']}{' or ' + said['also']['id'] if 'also' in said else ''} ({said['confidence']})" if said else "—"
    out += ["", "## Every run", "", *evaluate.table(["Batch", "Scenario", "Broken part", "Noticed after", "New engine", "", "Engine of Phase 2", "", "Simple comparison", ""], [
        [r["batch"], r["scenario"], r["expected"]["id"] if r["expected"] else "none", f"{r['detection_s']:.1f} s" if r["incident"] else "—",
         *(cell for k in KINDS for cell in (text(r, k), r["answers"]["1/delivered/0"]["outcome"][k] if r["incident"] else outcome(r["expected"], None, None)))]
        for r in runs])]
    return "\n".join(out) + "\n"


def main(argv):
    if len(argv) < 4:
        sys.exit(__doc__)
    runs, void, batches = load(argv[3:], json.loads(pathlib.Path(argv[2]).read_text(encoding="utf-8")))
    folder = pathlib.Path(argv[1])
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "results.json").write_text("[\n" + ",\n".join(json.dumps(r) for r in runs) + "\n]\n", encoding="utf-8")
    text = report(f"Results: {folder.name}", runs, void, batches)
    (folder / "results.md").write_text(text, encoding="utf-8")
    print(text)


if __name__ == "__main__":
    main(sys.argv)
