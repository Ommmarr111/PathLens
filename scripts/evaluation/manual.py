"""Manual baseline (MB-1, Execution Plan §4): the operator's list of incidents, and the operator's answers.

After a batch, on the machine that has it:
    python3 scripts/evaluation/manual.py sheet <batch folder> <operator folder>
writes <operator folder>/sheet.json: the batch's incidents in shuffled order, each with only what an analyzer starts from
(opened_at, service, symptom) and the candidates. The first repeat of every scenario comes first, so an operator who
stops halfway has still seen every scenario. <batch folder> is the output of collect.py.

The operator (see scripts/evaluation/manual/README.md):
    python3 scripts/evaluation/manual.py diagnose <operator folder> <operator name>
shows one incident at a time with its Grafana link, measures the time to the answer, and writes
<operator folder>/answers/<incident_id>.manual.json, which evaluate.py scores. Ctrl+C stops; the same command goes on
with the incidents that have no answer. An incident that was opened and not answered starts again from zero.

Standard library only. The operator folder must never hold fault_log.json, bundles or rules results.
"""
import json
import pathlib
import random
import re
import sys
import time
from datetime import datetime, timedelta, timezone

GRAFANA = "http://localhost:3001/d/pathlens-operator/pathlens-operator"
BEFORE, AFTER = timedelta(minutes=6), timedelta(minutes=3)
TIMEBOX_MIN = 10
VERSION = "manual-1"


def write(path, document):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(document, indent=1, ensure_ascii=False), encoding="utf-8")


def make_sheet(log, incidents, bundles, belongs, grace_s, shuffle=random.shuffle):
    """The incidents of the batch that have a bundle: first repeats, then the others, each part shuffled."""
    first, others, seen = [], [], set()
    for incident in incidents:
        bundle = bundles.get(incident["incident_id"])
        if bundle is None:
            continue
        run = next((r for r in log["runs"] if r["status"] == "completed" and belongs(incident, r, grace_s)), None)
        entry = {"incident": {key: bundle["incident"][key] for key in ("incident_id", "opened_at", "affected_service", "symptom")},
                 "bundle_id": bundle["bundle_id"], "candidates": bundle["candidates"]}
        new = run is not None and run["scenario_id"] not in seen
        if new:
            seen.add(run["scenario_id"])
        (first if new else others).append(entry)
    shuffle(first)
    shuffle(others)
    return first + others


def sheet(batch, folder):
    # Only here: these need the packages of scripts/README.md, and the operator does not.
    import evaluate
    from ai_contracts import CATALOGUE_FILE

    incidents, bundles, _ = evaluate.load_folder(batch)
    grace_s = evaluate.read(CATALOGUE_FILE)["evaluation"]["match_grace_s"]
    entries = make_sheet(evaluate.read(batch / "fault_log.json"), incidents, bundles, evaluate.belongs, grace_s)
    write(folder / "sheet.json", entries)
    print(f"{len(entries)} incidents for the operator in {folder / 'sheet.json'}")
    return 0


def grafana_link(opened_at):
    opened = datetime.fromisoformat(opened_at.replace("Z", "+00:00"))
    ms = [int((opened + shift).timestamp() * 1000) for shift in (-BEFORE, AFTER)]
    return f"{GRAFANA}?from={ms[0]}&to={ms[1]}"


def parse_suspects(text, candidates):
    """The candidates named in text, best first; [] for "none". Raises ValueError with a message for the operator."""
    names = [name for name in re.split(r"[\s,]+", text.strip().lower()) if name]
    if names == ["none"]:
        return []
    known = {c["id"].lower(): c for c in candidates}
    wrong = [name for name in names if name not in known]
    if wrong or not 1 <= len(names) <= 3 or len(set(names)) < len(names):
        raise ValueError(f"Not in the list: {', '.join(wrong)}" if wrong else "Name one to three different suspects, or none")
    return [known[name] for name in names]


def answer(entry, operator, suspects, confidence, explanation, duration_ms, produced_at):
    """An analysis result (contracts/ai/analysis-result.schema.json). The operator is asked for one confidence, so every rank has it."""
    return {
        "schema_version": "1.0",
        "bundle_id": entry["bundle_id"],
        "analyzer": {"kind": "manual", "name": f"operator-{operator}", "version": VERSION, "model": None},
        "produced_at": produced_at,
        "duration_ms": round(duration_ms, 3),
        "status": "ok" if suspects else "insufficient_evidence",
        "layer": {"value": suspects[0]["layer"] if suspects else None, "confidence": confidence if suspects else 0},
        "suspects": [{
            "rank": rank, "kind": s["kind"], "id": s["id"], "layer": s["layer"], "confidence": confidence,
            # The operator never sees the bundle, so the only value to point at is where the diagnosis started.
            "evidence": [{"pointer": "/incident/symptom", "observation": "Seen in Grafana, see the explanation."}],
            "explanation": explanation} for rank, s in enumerate(suspects, 1)],
        "summary": explanation,
    }


def ask(question, parse):
    while True:
        try:
            return parse(input(question))
        except ValueError as e:
            print(f"  {e}")


def percent(text):
    if not text.strip().isdigit() or int(text) > 100:
        raise ValueError("A whole number from 0 to 100")
    return int(text) / 100


def not_empty(text):
    if not text.strip():
        raise ValueError("One sentence, please")
    return text.strip()[:500]


def diagnose(folder, operator, clock=time.monotonic):
    entries = json.loads((folder / "sheet.json").read_text(encoding="utf-8"))
    files = [folder / "answers" / f"{e['incident']['incident_id']}.manual.json" for e in entries]
    print(f"{sum(f.exists() for f in files)} of {len(entries)} incidents are answered. Timebox: {TIMEBOX_MIN} minutes each. Ctrl+C stops.")
    for number, (entry, file) in enumerate(zip(entries, files), 1):
        if file.exists():
            continue
        input(f"\nIncident {number} of {len(entries)}. Press Enter to open it; the time starts then. ")
        started = clock()
        incident = entry["incident"]
        print(f"  Opened:   {incident['opened_at']} (UTC)\n  Service:  {incident['affected_service']}\n"
              f"  Symptom:  {incident['symptom']['kind']}: {incident['symptom']['description']}\n"
              f"  Grafana:  {grafana_link(incident['opened_at'])}\n"
              f"  Suspects: {', '.join(c['id'] for c in entry['candidates'])}")
        suspects = ask("  Your answer, one to three suspects, best first (for example: L3 R3), or none: ",
                       lambda text, e=entry: parse_suspects(text, e["candidates"]))
        duration_ms = (clock() - started) * 1000
        print(f"  Time: {duration_ms / 60000:.1f} min")
        confidence = ask("  How sure are you, 0 to 100: ", percent) if suspects else 0
        explanation = ask("  Why, in one sentence: ", not_empty)
        now = datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z")
        write(file, answer(entry, operator, suspects, confidence, explanation, duration_ms, now))
    print("\nEvery incident has an answer.")
    return 0


def main(argv):
    if len(argv) == 4 and argv[1] == "sheet":
        return sheet(pathlib.Path(argv[2]), pathlib.Path(argv[3]))
    if len(argv) == 4 and argv[1] == "diagnose" and re.fullmatch(r"[A-Za-z0-9-]{1,30}", argv[3]):
        try:
            return diagnose(pathlib.Path(argv[2]), argv[3].lower())
        except (KeyboardInterrupt, EOFError):
            print("\nStopped. The same command goes on from here.")
            return 0
    print(__doc__.strip(), file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv))
