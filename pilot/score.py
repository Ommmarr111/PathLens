"""Scores the pilot: right, wrong, no answer, not noticed, and false alarms.

    python3 pilot/score.py <output folder> <folder of part 1> [<folder of part 2> ...]

Every folder is what the workflow kept of one part (fault_log.json, incidents.json, bundles, rules results). Which incident
belongs to which run, and whether an answer is valid, is decided by scripts/evaluation/evaluate.py, unchanged. This script
adds what the pilot asks for: how often an answer is given (coverage), how often a given answer is right, and false alarms.

Writes results.json and results.md.
"""
import json
import math
import pathlib
import random
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
sys.path[:0] = [str(ROOT / "scripts"), str(ROOT / "scripts/evaluation")]
import ai_contracts  # noqa: E402
import evaluate  # noqa: E402

KINDS = ("rules", "simple")
SHUFFLES = 2000


def wilson(part, whole):
    if not whole:
        return "—"
    p, z = part / whole, 1.96
    middle, half = p + z * z / (2 * whole), z * math.sqrt(p * (1 - p) / whole + z * z / (4 * whole * whole))
    low, high = max(middle - half, 0) / (1 + z * z / whole), (middle + half) / (1 + z * z / whole)
    return f"{part} of {whole} ({100 * p:.0f} %, range {100 * low:.0f} to {100 * high:.0f} %)"


def load(folders):
    """One line per run, and per part the false alarms outside the runs and the quiet hours."""
    catalogue = evaluate.read(ai_contracts.CATALOGUE_FILE)
    plan = {e["scenario"]["scenario_id"]: e for e in evaluate.read(ROOT / "pilot/plan.json")["runs"]}
    lines, outside, quiet_h = [], [], 0.0
    for part, folder in enumerate(map(pathlib.Path, folders), 1):
        log = evaluate.read(folder / "fault_log.json")
        incidents, bundles, answers = evaluate.load_folder(folder)
        scored, false = evaluate.score_batch(log, catalogue, incidents, bundles, answers)
        outside += [f"part {part}: {i}" for i in false]
        times = [(ai_contracts.parse_time(r["start"]), ai_contracts.parse_time(r["end"])) for r in log["runs"]]
        quiet_h += sum((b[0] - a[1]).total_seconds() for a, b in zip(times, times[1:])) / 3600
        for line in scored:
            entry = plan[line["scenario_id"]]
            answer = answers.get(line["incident_id"], {})
            line.update(part=part, group=entry["group"], expected=entry["expected"], outcome={}, said={})
            for kind in KINDS:
                first = ((answer.get(kind) or {}).get("result") or {}).get("suspects") or []
                line["said"][kind] = {k: first[0][k] for k in ("kind", "id", "confidence")} if first else None
                line["outcome"][kind] = outcome(line, line["said"][kind])
            lines.append(line)
    return lines, outside, quiet_h


def outcome(line, said):
    if line["expected"] is None:
        return "false alarm" if line["incident_id"] else "quiet, as it should be"
    if not line["incident_id"]:
        return "not noticed"
    if said is None:
        return "no answer"
    return "right" if (said["kind"], said["id"]) == (line["expected"]["kind"], line["expected"]["id"]) else "wrong"


def count(lines, kind, *names):
    return sum(line["outcome"][kind] in names for line in lines)


def by_chance(faults, kind):
    """The share of right answers when the true causes are dealt out again at random: what a leak-free score gives by luck."""
    rng, causes = random.Random(1), [(f["expected"]["kind"], f["expected"]["id"]) for f in faults]
    said = [f["said"][kind] and (f["said"][kind]["kind"], f["said"][kind]["id"]) for f in faults]
    total = 0
    for _ in range(SHUFFLES):
        rng.shuffle(causes)
        total += sum(a == b for a, b in zip(said, causes))
    return total / SHUFFLES / len(faults)


def report(lines, outside, quiet_h):
    faults = [line for line in lines if line["expected"]]
    controls = [line for line in lines if not line["expected"]]
    noticed = [line for line in faults if line["incident_id"]]
    out = ["# Pilot results", "", "Written by `pilot/score.py`. The ranges are 95 % Wilson ranges; all runs are on one network, so they say nothing about other networks.", ""]
    rows = [["Faults noticed", wilson(len(noticed), len(faults)), "same incidents"]]
    for title, top, bottom in (
            ("Main score: right, of all faults", ("right",), None),
            ("Coverage: one part named, of the noticed faults", ("right", "wrong"), noticed),
            ("Abstention: no answer, of the noticed faults", ("no answer",), noticed),
            ("Right, when one part is named", ("right",), "named")):
        cells = []
        for kind in KINDS:
            whole = len(faults) if bottom is None else count(faults, kind, "right", "wrong") if bottom == "named" else len(bottom)
            cells.append(wilson(count(faults, kind, *top), whole))
        rows.append([title, *cells])
    sure = [str(sum(f["outcome"][k] == "wrong" and f["said"][k]["confidence"] >= 0.8 for f in faults)) for k in KINDS]
    rows.append(["Second score: right minus wrong", *(str(count(faults, k, "right") - count(faults, k, "wrong")) for k in KINDS)])
    rows += [["Wrong with a confidence of 0.8 or more", *sure],
             ["False alarms in the control runs", wilson(len(controls) - count(controls, "rules", "quiet, as it should be"), len(controls)), "same incidents"],
             ["False alarms between the runs", f"{len(outside)} in {quiet_h:.1f} quiet hours", "same incidents"],
             ["Right by luck (causes dealt out again)", *(f"{100 * by_chance(faults, k):.0f} %" for k in KINDS)]]
    out += evaluate.table(["", "Rules", "Simple comparison"], rows)
    out += ["", "## By group", ""]
    groups = list(dict.fromkeys(line["group"] for line in sorted(lines, key=lambda line: (line["expected"] is None, line["group"]))))
    names = ("right", "wrong", "no answer", "not noticed", "false alarm", "quiet, as it should be")
    out += evaluate.table(["Group", "Runs", *names, "simple: right"], [
        [g, len(mine), *(count(mine, "rules", n) or "" for n in names), count(mine, "simple", "right") or ""]
        for g in groups for mine in [[line for line in lines if line["group"] == g]]])
    out += ["", "## Every run", ""]

    def text(said):
        return f"{said['kind']} {said['id']} ({said['confidence']})" if said else "—"
    out += evaluate.table(["Part", "Scenario", "Group", "True cause", "Noticed after", "Rules said", "Rules", "Simple said", "Simple"], [
        [line["part"], line["scenario_id"], line["group"], "{kind} {id}".format(**line["expected"]) if line["expected"] else "none",
         f"{line['detection_s']:.1f} s" if line["incident_id"] else "—", text(line["said"]["rules"]), line["outcome"]["rules"],
         text(line["said"]["simple"]), line["outcome"]["simple"]] for line in lines])
    if outside:
        out += ["", "Alarms between the runs: " + ", ".join(outside)]
    return "\n".join(out) + "\n"


def main(argv):
    if len(argv) < 3:
        sys.exit(__doc__)
    lines, outside, quiet_h = load(argv[2:])
    folder = pathlib.Path(argv[1])
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "results.json").write_text(json.dumps({"runs": lines, "alarms_between_runs": outside, "quiet_hours": round(quiet_h, 2)}, indent=1) + "\n", encoding="utf-8")
    text = report(lines, outside, quiet_h)
    (folder / "results.md").write_text(text, encoding="utf-8")
    print(text)


if __name__ == "__main__":
    main(sys.argv)
