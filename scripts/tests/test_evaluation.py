"""Tests for scripts/evaluation with a made-up batch of 28 runs (no lab, no back-end, no AI). Run from the repository
root: python3 -m unittest discover -s scripts/tests
"""
import contextlib
import copy
import io
import json
import pathlib
import sys
import tempfile
import unittest
from datetime import datetime, timedelta, timezone

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
sys.path.insert(0, str(ROOT / "scripts" / "evaluation"))
import ai_contracts  # noqa: E402
import collect  # noqa: E402
import evaluate  # noqa: E402

CATALOGUE = evaluate.read(ai_contracts.CATALOGUE_FILE)
TOPOLOGY = ai_contracts.load_topology()
BUNDLE = evaluate.read(ai_contracts.CONTRACTS / "examples" / "evidence-bundle.l3-delay.json")
RESULT = evaluate.read(ai_contracts.CONTRACTS / "examples" / "analysis-result.l3-delay.rules.json")
UNDETECTED = "f8-microburst-l3"
MODELS = {"rules": None, "ai": "fake-model-1", "manual": None}


def text(time):
    return time.strftime("%Y-%m-%dT%H:%M:%SZ")


def fault_log():
    """Every scenario twice: runs 1 to 14 are the first repeat, 15 to 28 the second."""
    time, runs = datetime(2027, 3, 1, 8, 0, tzinfo=timezone.utc), []
    for repeat in (1, 2):
        for s in CATALOGUE["scenarios"]:
            fault, _, _ = ai_contracts.scenario_context(CATALOGUE, TOPOLOGY, s)
            end = time + timedelta(seconds=s["duration_s"])
            runs.append({
                "run_id": f"run-{len(runs) + 1:04}", "scenario_id": s["scenario_id"], "repeat": repeat, "fault_no": fault["fault_no"],
                "fault_type": fault["fault_type"], "variant": s["variant"], "layer": fault["layer"], "target": s["target"],
                "target_link": TOPOLOGY.link_of(s["target"]) if fault["layer"] == "network" else None,
                "parameters": s["parameters"], "start": text(time), "end": text(end), "status": "completed",
                "commands": ai_contracts.render_commands(CATALOGUE, TOPOLOGY, s)})
            time = end + timedelta(seconds=500)
    return {"schema_version": "1.0", "catalogue_version": CATALOGUE["catalogue_version"], "runs": runs}


def result(kind, bundle, suspect, ms=1000.0):
    answer = copy.deepcopy(RESULT)
    answer.update(bundle_id=bundle["bundle_id"], duration_ms=ms, suspects=answer["suspects"][:1],
                  analyzer={"kind": kind, "name": f"pathlens-{kind}", "version": "1", "model": MODELS[kind]})
    answer["suspects"][0].update(suspect)
    answer["layer"]["value"] = suspect["layer"]
    return answer


class Evaluation(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = pathlib.Path(temporary.name)
        self.log = fault_log()
        self.save("fault_log.json", self.log)
        self.incidents = []
        for run in self.log["runs"]:
            if run["scenario_id"] != UNDETECTED:
                self.incident(ai_contracts.parse_time(run["start"]) + timedelta(seconds=10))
                for kind, ms in (("rules", 2.0), ("ai", 9000.0), ("manual", 180000.0)):
                    self.answer(run, kind, ai_contracts.expected_suspect(run), ms)

    def save(self, name, document):
        (self.folder / name).write_text(json.dumps(document), encoding="utf-8")

    def name(self, run):
        return "inc-" + text(ai_contracts.parse_time(run["start"]) + timedelta(seconds=10)).replace(":", "")

    def incident(self, opened, with_bundle=True):
        name = "inc-" + text(opened).replace(":", "")
        incident = {**BUNDLE["incident"], "incident_id": name, "opened_at": text(opened)}
        self.incidents.append(incident)
        self.save("incidents.json", self.incidents)
        if with_bundle:
            self.save(f"{name}.bundle.json", {**BUNDLE, "bundle_id": f"{name}-b1", "incident": incident})
        return name

    def answer(self, run, kind, suspect, ms=1000.0):
        bundle = evaluate.read(self.folder / f"{self.name(run)}.bundle.json")
        document = result(kind, bundle, suspect, ms)
        if kind == "ai":
            document = {"valid": True, "errors": [], "result": document, "raw_output": None}
        self.save(f"{self.name(run)}.{kind}.json", document)

    def run_of(self, scenario, repeat=1):
        return next(r for r in self.log["runs"] if (r["scenario_id"], r["repeat"]) == (scenario, repeat))

    def evaluate(self, expected_exit=0):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            code = evaluate.main(["evaluate.py", str(self.folder / "fault_log.json"), str(self.folder)])
        self.assertEqual(code, expected_exit, out.getvalue())
        self.output = out.getvalue()
        if code == 0:
            self.report = (self.folder / "results.md").read_text(encoding="utf-8")
            return evaluate.read(self.folder / "results.json")

    def test_the_made_up_log_follows_the_contract(self):
        self.assertEqual(ai_contracts.fault_log_errors(self.log, CATALOGUE, TOPOLOGY), [])

    def test_a_perfect_batch(self):
        results = self.evaluate()
        for kind in ("rules", "ai", "manual"):
            row = results["summary"][kind]
            self.assertEqual([row[k] for k in ("answers", "top1", "top3", "layer_correct", "refused", "invalid")], [26, 26, 26, 26, 0, 0], kind)
            self.assertEqual([row[k] for k in ("consistent", "repeated", "network_blamed", "negative_answers")], [13, 13, 0, 4], kind)
        self.assertEqual(results["summary"]["ai"]["median_ms"], 9000)
        # Every made-up bundle is the 200 ms delay on L3, so the simple comparison says L3 26 times: right in the runs on L3.
        on_l3 = sum(run["target_link"] == "L3" and run["scenario_id"] != UNDETECTED for run in self.log["runs"])
        simple = results["summary"]["simple"]
        self.assertEqual([simple[k] for k in ("answers", "top1", "invalid")], [26, on_l3, 0])
        self.assertEqual(results["false_positives"], [])
        self.assertIn("| 28 | 26/28 (93 %) | 10.0 s | 10.0 s | 0 | 0 |", self.report)
        self.assertIn(f"run-0014 ({UNDETECTED})", self.report)
        self.assertNotIn("Every answer of each analyzer", self.report)

    def test_a_wrong_and_unequal_answer(self):
        self.answer(self.run_of("f7-cpu-checkout"), "ai", {"kind": "link", "id": "L2", "layer": "network"})
        ai = self.evaluate()["summary"]["ai"]
        self.assertEqual([ai[k] for k in ("top1", "layer_correct", "network_blamed", "consistent", "invalid")], [25, 25, 1, 12, 0])

    def test_second_place_counts_for_the_first_three_only(self):
        run = self.run_of("f2-delay-l3")
        path = self.folder / f"{self.name(run)}.rules.json"
        document = evaluate.read(path)
        document["suspects"] = copy.deepcopy(RESULT["suspects"][:2])
        document["suspects"][0].update(id="L2")
        document["suspects"][1].update(kind="link", id="L3")
        self.save(path.name, document)
        rules = self.evaluate()["summary"]["rules"]
        self.assertEqual((rules["top1"], rules["top3"], rules["layer_correct"]), (25, 26, 26))

    def test_invalid_answers_are_wrong_and_never_crash(self):
        first, second, third = (self.run_of(s) for s in ("f1-loss-l2", "f4-down-l2", "f5-dns-stop"))
        self.save(f"{self.name(first)}.ai.json", {"valid": False, "errors": ["answer: not a JSON object"], "result": None, "raw_output": "L2"})
        broken = result("ai", evaluate.read(self.folder / f"{self.name(second)}.bundle.json"), ai_contracts.expected_suspect(second))
        del broken["suspects"]
        self.save(f"{self.name(second)}.ai.json", {"valid": False, "errors": ["schema"], "result": broken, "raw_output": None})
        # The right suspect with evidence that does not exist: found by the checks here, whatever the file says.
        self.answer(third, "ai", {**ai_contracts.expected_suspect(third), "evidence": [{"pointer": "/no/such", "observation": "x"}]})
        ai = self.evaluate()["summary"]["ai"]
        self.assertEqual([ai[k] for k in ("answers", "invalid", "top1", "top3", "consistent")], [26, 3, 23, 23, 10])
        self.assertIn("invalid ✗", self.report)

    def test_a_refusal_is_valid_but_not_right(self):
        run = self.run_of("f6-db-overload")
        refusal = result("ai", evaluate.read(self.folder / f"{self.name(run)}.bundle.json"), ai_contracts.expected_suspect(run))
        refusal.update(status="insufficient_evidence", suspects=[], layer={"value": None, "confidence": 0})
        self.save(f"{self.name(run)}.ai.json", {"valid": True, "errors": [], "result": refusal, "raw_output": None})
        ai = self.evaluate()["summary"]["ai"]
        self.assertEqual([ai[k] for k in ("refused", "invalid", "top1", "layer_correct")], [1, 0, 25, 25])

    def test_only_common_runs_are_compared(self):
        for run in self.log["runs"][14:]:
            (self.folder / f"{self.name(run)}.manual.json").unlink(missing_ok=True)
        self.evaluate()
        self.assertIn("Comparison on the 13 runs that every analyzer answered", self.report)
        self.assertIn("Every answer of each analyzer", self.report)

    def test_false_positives_and_extra_incidents(self):
        first = self.log["runs"][0]
        quiet = self.incident(ai_contracts.parse_time(first["end"]) + timedelta(seconds=200), with_bundle=False)
        self.incident(ai_contracts.parse_time(first["end"]) + timedelta(seconds=50))
        self.incident(ai_contracts.parse_time(first["start"]) - timedelta(seconds=100))
        results = self.evaluate()
        self.assertEqual(results["false_positives"], [quiet])
        self.assertEqual(results["runs"][0]["extra_incidents"], 1)
        self.assertEqual(results["runs"][0]["incident_id"], self.name(first))

    def test_aborted_runs_are_not_scored_and_their_incident_is_no_false_positive(self):
        self.log["runs"][0]["status"] = "aborted"
        self.save("fault_log.json", self.log)
        results = self.evaluate()
        self.assertEqual((len(results["runs"]), results["false_positives"]), (27, []))

    def test_an_incident_without_a_bundle_is_detected_but_not_answered(self):
        for path in self.folder.glob(self.name(self.log["runs"][0]) + ".*"):
            path.unlink()
        results = self.evaluate()
        self.assertEqual(results["summary"]["rules"]["answers"], 25)
        self.assertIn("without an evidence bundle: run-0001", self.report)

    def test_the_files_of_the_incident_check(self):
        (self.folder / "incidents.json").unlink()
        for path in list(self.folder.glob("*.rules.json")):
            path.rename(path.with_name(path.name.replace(".rules.json", ".result.json")))
        self.assertEqual(self.evaluate()["summary"]["rules"]["top1"], 26)

    def test_wrong_input(self):
        run = self.log["runs"][0]
        self.save(f"{self.name(run)}.manual.json", evaluate.read(self.folder / f"{self.name(run)}.rules.json"))
        self.evaluate(expected_exit=1)
        self.assertIn("analyzer.kind is not manual", self.output)
        self.log["runs"][0]["target"] = "R1:eth1"
        self.save("fault_log.json", self.log)
        self.evaluate(expected_exit=1)

    def test_answers_of_two_versions_are_reported(self):
        path = self.folder / f"{self.name(self.log['runs'][0])}.rules.json"
        document = evaluate.read(path)
        document["analyzer"]["version"] = "2"
        self.save(path.name, document)
        self.evaluate()
        self.assertIn("WARNING rules", self.output)


class Collect(unittest.TestCase):
    def test_what_is_saved_can_be_evaluated(self):
        log = fault_log()
        log["runs"] = log["runs"][:1]
        run, calls = log["runs"][0], []
        opened = text(ai_contracts.parse_time(run["start"]) + timedelta(seconds=10))
        incidents = [{"incident_id": "inc-1", "opened_at": opened}, {"incident_id": "inc-2", "opened_at": opened}]
        bundle = {**BUNDLE, "incident": {**BUNDLE["incident"], "incident_id": "inc-1", "opened_at": opened}}
        analysis = {"valid": True, "errors": [], "raw_output": None,
                    "result": result("rules", bundle, ai_contracts.expected_suspect(run))}

        def call(path):
            calls.append(path)
            if path.startswith("/api/incidents?"):
                return {"incidents": incidents, "truncated": False}
            if path == "/api/incidents/inc-1/evidence":
                return bundle
            return {"evidence_ready": path.endswith("inc-1"), "latest_analyses": {"rules": analysis, "ai": None}}

        with tempfile.TemporaryDirectory() as temporary:
            folder = pathlib.Path(temporary)
            self.assertEqual(collect.collect(log, call, folder, 60), (2, 1))
            self.assertEqual(sorted(p.name for p in folder.iterdir()),
                             ["fault_log.json", "inc-1.bundle.json", "inc-1.rules.json", "incidents.json"])
            lines, false = evaluate.score_batch(log, CATALOGUE, *evaluate.load_folder(folder))
        self.assertEqual((lines[0]["analyzers"]["rules"]["top1"], lines[0]["extra_incidents"], false), (True, 1, []))
        self.assertIn("start=2027-03-01T08%3A00%3A00Z", calls[0])

    def test_a_truncated_list_stops(self):
        with self.assertRaises(SystemExit):
            collect.collect(fault_log(), lambda path: {"incidents": [], "truncated": True}, pathlib.Path("."), 60)


class ManualResults(unittest.TestCase):
    def test_manual_is_a_kind_without_a_model(self):
        manual = result("manual", BUNDLE, {"kind": "link", "id": "L3", "layer": "network"})
        self.assertEqual(ai_contracts.result_errors(manual, BUNDLE), [])
        manual["analyzer"]["model"] = "a model"
        self.assertNotEqual(ai_contracts.result_errors(manual, BUNDLE), [])


if __name__ == "__main__":
    unittest.main()
