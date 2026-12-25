"""Counts right, wrong and no answer: python3 pilot/recheck/count.py <variants folder> <answers.json of the replay>"""
import collections
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "scripts"), str(ROOT / "scripts/evaluation")]
import biggest_change  # noqa: E402

folder, answers = pathlib.Path(sys.argv[1]), json.loads(pathlib.Path(sys.argv[2]).read_text())
expected = {r["scenario_id"]: r["expected"] for r in json.loads((ROOT / "pilot/results/results.json").read_text())["runs"]}


def outcome(suspects, cause):
    if not suspects:
        return "no answer"
    return "right" if (suspects[0]["kind"], suspects[0]["id"]) == (cause["kind"], cause["id"]) else "wrong"


counts = collections.defaultdict(collections.Counter)
for row in answers:
    group = row["variant"].rsplit("-", 1)[0] if row["variant"].startswith("routers") else row["variant"]
    bundle = json.loads((folder / row["variant"] / f"{row['scenario']}.bundle.json").read_text())
    for analyzer, suspects in (("rules", row["suspects"]), ("simple", biggest_change.analyze(bundle)["suspects"])):
        counts[group, analyzer][outcome(suspects, expected[row["scenario"]])] += 1
print("| Evidence | Analyzer | Right | Wrong | No answer |\n|---|---|---|---|---|")
for (group, analyzer), c in counts.items():
    print(f"| {group} | {analyzer} | {c['right']} | {c['wrong']} | {c['no answer']} |")
