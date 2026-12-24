"""Tests for scripts/evaluation/manual.py: the operator's list and answers. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import builtins
import contextlib
import io
import json
import pathlib
import sys
import tempfile
import unittest
from unittest import mock

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
sys.path.insert(0, str(ROOT / "scripts" / "evaluation"))
import ai_contracts  # noqa: E402
import evaluate  # noqa: E402
import manual  # noqa: E402

BUNDLE = evaluate.read(ai_contracts.CONTRACTS / "examples" / "evidence-bundle.l3-delay.json")
ENTRY = {"incident": BUNDLE["incident"], "bundle_id": BUNDLE["bundle_id"], "candidates": BUNDLE["candidates"]}


class Sheet(unittest.TestCase):
    def test_first_repeats_come_first_and_nothing_gives_the_answer_away(self):
        incidents, bundles, runs = [], {}, []
        for number, scenario in enumerate(["f1", "f1", "f2", "f3", "f2"]):
            incident = {**BUNDLE["incident"], "incident_id": f"inc-{number}"}
            incidents.append(incident)
            bundles[incident["incident_id"]] = {**BUNDLE, "bundle_id": f"b-{number}", "incident": incident}
            runs.append({"run_id": number, "scenario_id": scenario, "status": "completed"})
        incidents.append({"incident_id": "inc-no-bundle"})

        entries = manual.make_sheet({"runs": runs}, incidents, bundles,
                                    lambda i, r, grace_s: i["incident_id"] == f"inc-{r['run_id']}", 60, shuffle=list.reverse)

        self.assertEqual([e["incident"]["incident_id"] for e in entries], ["inc-3", "inc-2", "inc-0", "inc-4", "inc-1"])
        for entry in entries:
            self.assertEqual(set(entry), {"incident", "bundle_id", "candidates"})
            self.assertEqual(set(entry["incident"]), {"incident_id", "opened_at", "affected_service", "symptom"})


class Diagnose(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.folder = pathlib.Path(self.temp.name)
        manual.write(self.folder / "sheet.json", [ENTRY])

    def diagnose(self, *lines):
        times, out = iter([100.0, 190.5]), io.StringIO()
        with mock.patch.object(builtins, "input", mock.Mock(side_effect=lines)), contextlib.redirect_stdout(out):
            manual.diagnose(self.folder, "ali", clock=lambda: next(times))
        return out.getvalue()

    def stored(self):
        return evaluate.read(self.folder / "answers" / "inc-0001.manual.json")

    def test_the_answer_passes_the_same_checks_as_the_analyzers(self):
        out = self.diagnose("", "l3, R3 checkout", "80", "RTT on L3 rose to 200 ms")
        self.assertIn("from=1802267982000&to=1802268522000", out)
        answer = self.stored()
        self.assertEqual(ai_contracts.result_errors(answer, BUNDLE), [])
        self.assertEqual([(s["rank"], s["id"]) for s in answer["suspects"]], [(1, "L3"), (2, "R3"), (3, "checkout")])
        self.assertEqual((answer["analyzer"]["name"], answer["layer"]["value"], answer["duration_ms"]), ("operator-ali", "network", 90500.0))

    def test_none_is_a_refusal(self):
        self.diagnose("", "none", "Nothing stands out")
        self.assertEqual(ai_contracts.result_errors(self.stored(), BUNDLE), [])
        self.assertEqual(self.stored()["status"], "insufficient_evidence")

    def test_a_wrong_name_is_asked_again(self):
        out = self.diagnose("", "L9", "L3 L3", "", "L3", "eighty", "101", "80", " ", "because")
        self.assertIn("Not in the list: l9", out)
        self.assertEqual(len(self.stored()["suspects"]), 1)

    def test_an_answered_incident_is_not_asked_again(self):
        self.diagnose("", "L3", "80", "because")
        before = self.stored()
        self.assertIn("1 of 1 incidents are answered", self.diagnose())
        self.assertEqual(self.stored(), before)


class Files(unittest.TestCase):
    def test_the_dashboard_has_the_link_panels_of_the_platform(self):
        operator = evaluate.read(ROOT / "scripts" / "evaluation" / "manual" / "dashboard.json")
        links = evaluate.read(ROOT / "ops" / "grafana" / "dashboards" / "pathlens-links.json")
        self.assertEqual([(p["title"], p["targets"]) for p in operator["panels"][4:]], [(p["title"], p["targets"]) for p in links["panels"]])
        self.assertIn(operator["uid"], manual.GRAFANA)


if __name__ == "__main__":
    unittest.main()
