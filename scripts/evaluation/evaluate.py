"""Score a whole batch: rules, AI and a simple comparison on the same fault runs (AI-6, AI-7).

Usage, from the repository root:
    python3 scripts/evaluation/evaluate.py <fault_log.json> <folder> [<output folder>]

The folder holds, for each incident <name>:
    <name>.bundle.json                      the evidence bundle
    <name>.rules.json or <name>.result.json the rule engine's result (collect.py, or .github/scripts/incident-check.py)
    <name>.ai.json                          the AI's answer (python -m pathlens_ai.batch)
    <name>.manual.json                      a person's result, analyzer.kind manual (not planned any more, D-086)
and, from collect.py, incidents.json: all incidents of the batch. Without it the bundles are the incidents, and an
incident that has no bundle is not counted.

The column simple needs no file: biggest_change.py answers every bundle here (D-086).

Writes results.json (every score) and results.md (the tables) to the output folder, default <folder>.
Exit code 0 when the batch was scored, 1 when the input is wrong, 2 for wrong arguments.

How it counts (contracts/ai/README.md "Scoring", Phase 2 Baseline §4.9):
- Only completed runs. The first incident that opened between a run's start and its end + match_grace_s is the run's.
- An invalid answer is wrong in every accuracy column, and has its own column.
- A refusal (insufficient_evidence) names no suspect, so it is wrong too, and has its own column.
- Consistent: both repeats of a scenario have a valid answer with the same first suspect.
- A false positive is an incident that belongs to no run. One that fits an aborted run is not counted.
"""
import json
import pathlib
import statistics
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import ai_contracts  # noqa: E402
import biggest_change  # noqa: E402
from ai_contracts import parse_time  # noqa: E402

SUFFIXES = {"rules": (".rules.json", ".result.json"), "ai": (".ai.json",), "manual": (".manual.json",)}
KINDS = ("rules", "ai", "simple", "manual")


def read(path):
    return json.loads(pathlib.Path(path).read_text(encoding="utf-8"))


def load_folder(folder):
    """(incidents by opened_at, {incident_id: bundle}, {incident_id: {analyzer: answer}}). An answer is {result, valid}."""
    bundles, answers = {}, {}
    for path in sorted(folder.glob("*.bundle.json")):
        bundle, name = read(path), path.name.removesuffix(".bundle.json")
        incident_id = bundle["incident"]["incident_id"]
        if incident_id in bundles:
            raise ValueError(f"{path.name}: incident {incident_id} has two bundles")
        bundles[incident_id], answers[incident_id] = bundle, {}
        simple = biggest_change.analyze(bundle)
        answers[incident_id]["simple"] = {"result": simple, "valid": not ai_contracts.result_errors(simple, bundle)}
        for kind, suffixes in SUFFIXES.items():
            found = next((folder / (name + s) for s in suffixes if (folder / (name + s)).exists()), None)
            document = read(found) if found else None
            if document is None:
                continue
            # Either the result alone, or an Analysis with valid, errors, result and raw_output.
            result = document["result"] if "raw_output" in document else document
            if result is not None and result.get("analyzer", {}).get("kind") != kind:
                raise ValueError(f"{found.name}: analyzer.kind is not {kind}")
            answers[incident_id][kind] = {
                "result": result,
                # Checked again here, so every analyzer passes the same checks; what the service found wrong stays wrong.
                "valid": document.get("valid", True) and result is not None and not ai_contracts.result_errors(result, bundle),
            }
    listing = folder / "incidents.json"
    incidents = read(listing) if listing.exists() else [b["incident"] for b in bundles.values()]
    return sorted(incidents, key=lambda i: parse_time(i["opened_at"])), bundles, answers


def belongs(incident, run, grace_s):
    opened = parse_time(incident["opened_at"])
    return parse_time(run["start"]) <= opened and (opened - parse_time(run["end"])).total_seconds() <= grace_s


def score_answer(run, bundle, answer, negative, grace_s):
    result = answer["result"]
    line = {"valid": answer["valid"], "layer_correct": False, "top1": False, "top3": False, "refused": False,
            "first": None, "network_blamed": False, "duration_ms": (result or {}).get("duration_ms")}
    if answer["valid"]:
        scores = ai_contracts.score(run, bundle, result, grace_s)
        line.update({key: scores[key] for key in ("layer_correct", "top1", "top3")})
        line["refused"] = result["status"] == "insufficient_evidence"
        line["first"] = f"{result['suspects'][0]['kind']} {result['suspects'][0]['id']}" if result["suspects"] else None
        line["network_blamed"] = negative and result["layer"]["value"] == "network"
    return line


def score_batch(log, catalogue, incidents, bundles, answers):
    grace_s = catalogue["evaluation"]["match_grace_s"]
    negative = {f["fault_type"] for f in catalogue["fault_types"] if f["negative_case"]}
    lines, used = [], set()
    for run in log["runs"]:
        mine = [i for i in incidents if belongs(i, run, grace_s) and i["incident_id"] not in used]
        used.update(i["incident_id"] for i in mine)
        if run["status"] != "completed":
            continue
        first = mine[0] if mine else None
        bundle = bundles.get(first["incident_id"]) if first else None
        lines.append({
            **{key: run[key] for key in ("run_id", "scenario_id", "repeat", "fault_no", "fault_type")},
            "negative_case": run["fault_type"] in negative,
            "expected": "{kind} {id}".format(**ai_contracts.expected_suspect(run)),
            "incident_id": first and first["incident_id"],
            "extra_incidents": max(len(mine) - 1, 0),
            "detection_s": first and round((parse_time(first["opened_at"]) - parse_time(run["start"])).total_seconds(), 3),
            "has_bundle": bundle is not None,
            "analyzers": {kind: score_answer(run, bundle, answer, run["fault_type"] in negative, grace_s)
                          for kind, answer in answers.get(first["incident_id"], {}).items()} if bundle else {},
        })
    # collect.py asks for the time of the batch only; a folder may hold more, for example from the start-up of the lab.
    start = min(parse_time(r["start"]) for r in log["runs"])
    end = max(parse_time(r["end"]) for r in log["runs"])
    false = [i["incident_id"] for i in incidents if i["incident_id"] not in used
             and start <= parse_time(i["opened_at"]) and (parse_time(i["opened_at"]) - end).total_seconds() <= grace_s]
    return lines, false


def summarise(lines, kind):
    """The row of one analyzer over the lines that have its answer."""
    mine = [(line, line["analyzers"][kind]) for line in lines if kind in line["analyzers"]]
    scores = [s for _, s in mine]
    by_scenario = {}
    for line, s in mine:
        by_scenario.setdefault(line["scenario_id"], []).append(s)
    pairs = [group for group in by_scenario.values() if len(group) > 1]
    times = [s["duration_ms"] for s in scores if s["duration_ms"] is not None]
    count = lambda key: sum(bool(s[key]) for s in scores)  # noqa: E731
    return {
        "answers": len(scores), "top1": count("top1"), "top3": count("top3"), "layer_correct": count("layer_correct"),
        "refused": count("refused"), "invalid": sum(not s["valid"] for s in scores),
        "network_blamed": count("network_blamed"),
        "negative_answers": sum(line["negative_case"] for line, _ in mine),
        "consistent": sum(all(s["valid"] for s in g) and len({s["first"] for s in g}) == 1 for g in pairs),
        "repeated": len(pairs),
        "median_ms": round(statistics.median(times), 3) if times else None,
        "max_ms": max(times) if times else None,
    }


def share(part, whole):
    return f"{part}/{whole} ({100 * part / whole:.0f} %)" if whole else "—"


def duration(ms):
    return "—" if ms is None else f"{ms / 1000:.1f} s" if ms >= 1000 else f"{ms:.1f} ms"


def table(header, rows):
    return ["| " + " | ".join(header) + " |", "|" + "---|" * len(header)] + ["| " + " | ".join(map(str, r)) + " |" for r in rows]


def comparison(lines, kinds):
    rows = []
    for kind in kinds:
        s = summarise(lines, kind)
        n = s["answers"]
        rows.append([kind, share(s["top1"], n), share(s["top3"], n), share(s["layer_correct"], n), s["refused"], s["invalid"],
                     share(s["network_blamed"], s["negative_answers"]), share(s["consistent"], s["repeated"]),
                     duration(s["median_ms"]), duration(s["max_ms"])])
    return table(["Analyzer", "First suspect right", "In the first 3", "Layer right", "Refused", "Invalid",
                  "Network blamed in faults 6 and 7", "Same answer in both repeats", "Median time", "Longest time"], rows)


def report(lines, false, kinds, versions):
    detected = [line for line in lines if line["incident_id"]]
    seconds = [line["detection_s"] for line in detected]
    out = ["# Evaluation results", "", "Written by `scripts/evaluation/evaluate.py`; how it counts is in its first lines.", ""]
    out += [f"- **{kind}:** {', '.join(versions[kind]) or 'no readable answer'}" for kind in kinds]
    out += ["", "`simple` blames whatever changed most (`biggest_change.py`). It replaces the diagnosis by a person (D-086) and is not one."]
    out += ["", "## Detection", ""]
    out += table(["Completed runs", "Detected", "Median time to detect", "Longest", "False positives", "Extra incidents"],
                 [[len(lines), share(len(detected), len(lines)), f"{statistics.median(seconds):.1f} s" if seconds else "—",
                   f"{max(seconds):.1f} s" if seconds else "—", len(false), sum(line["extra_incidents"] for line in lines)]])
    missed = [f"{line['run_id']} ({line['scenario_id']})" for line in lines if not line["incident_id"]]
    if missed:
        out += ["", f"Not detected, so no analyzer could answer: {', '.join(missed)}."]
    no_bundle = [line["run_id"] for line in detected if not line["has_bundle"]]
    if no_bundle:
        out += ["", f"Detected, but without an evidence bundle: {', '.join(no_bundle)}."]

    # Analyzers are only compared on the runs that all of them answered.
    common = [line for line in lines if kinds and all(kind in line["analyzers"] for kind in kinds)]
    out += ["", f"## Comparison on the {len(common)} runs that every analyzer answered", ""] + comparison(common, kinds)
    if any(summarise(lines, kind)["answers"] != len(common) for kind in kinds):
        out += ["", "## Every answer of each analyzer", "", "Not a comparison: the analyzers answered different runs.", ""]
        out += comparison(lines, kinds)

    out += ["", "## First suspect right, per fault", ""]
    faults = sorted({(line["fault_no"], line["fault_type"]) for line in lines})
    out += table(["Fault", "Runs", "Detected", *kinds],
                 [[f"{no} `{name}`", sum(line["fault_no"] == no for line in lines), sum(line["fault_no"] == no for line in detected),
                   *(share(s["top1"], s["answers"]) for s in (summarise([line for line in lines if line["fault_no"] == no], k) for k in kinds))]
                  for no, name in faults])

    def cell(line, kind):
        s = line["analyzers"].get(kind)
        if s is None:
            return "—"
        said = "invalid" if not s["valid"] else s["first"] or "refused"
        return f"{said} {'✓' if s['top1'] else '✗'}"

    out += ["", "## Every run", ""]
    out += table(["Run", "Scenario", "Expected", "Detected after", *kinds],
                 [[line["run_id"], line["scenario_id"], line["expected"],
                   f"{line['detection_s']:.1f} s" if line["incident_id"] else "not detected", *(cell(line, k) for k in kinds)] for line in lines])
    if false:
        out += ["", f"False positives: {', '.join(false)}."]
    return "\n".join(out) + "\n"


def main(argv):
    if len(argv) not in (3, 4):
        print(__doc__.strip(), file=sys.stderr)
        return 2
    folder, output = pathlib.Path(argv[2]), pathlib.Path(argv[-1])
    catalogue, log = read(ai_contracts.CATALOGUE_FILE), read(argv[1])
    errors = ai_contracts.fault_log_errors(log, catalogue, ai_contracts.load_topology())
    if not errors and not any(run["status"] == "completed" for run in log["runs"]):
        errors = ["the fault log has no completed run"]
    if not errors:
        try:
            incidents, bundles, answers = load_folder(folder)
        except ValueError as e:
            errors = [str(e)]
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1
    lines, false = score_batch(log, catalogue, incidents, bundles, answers)
    kinds = [kind for kind in KINDS if any(kind in line["analyzers"] for line in lines)]
    versions = {kind: sorted({" ".join(filter(None, (a["result"]["analyzer"]["version"], a["result"]["analyzer"]["model"])))
                              for by_kind in answers.values() for k, a in by_kind.items() if k == kind and a["valid"]}) for kind in kinds}
    text = report(lines, false, kinds, versions)
    output.mkdir(parents=True, exist_ok=True)
    (output / "results.md").write_text(text, encoding="utf-8")
    summary = {kind: summarise(lines, kind) for kind in kinds}
    (output / "results.json").write_text(json.dumps(
        {"versions": versions, "summary": summary, "false_positives": false, "runs": lines}, indent=1, ensure_ascii=False), encoding="utf-8")
    print(f"{len(lines)} runs scored: {output / 'results.md'}")
    for kind in kinds:
        if len(versions[kind]) > 1:
            print(f"WARNING {kind}: answers of different versions in one batch: {', '.join(versions[kind])}")
    return 0


if __name__ == "__main__":
    # A Windows console may not know every character.
    sys.stdout.reconfigure(errors="replace")
    sys.stderr.reconfigure(errors="replace")
    sys.exit(main(sys.argv))
