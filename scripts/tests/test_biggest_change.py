"""Tests for scripts/evaluation/biggest_change.py. Run from the repository root: python3 -m unittest discover -s scripts/tests"""
import copy
import json
import pathlib
import sys
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
sys.path.insert(0, str(ROOT / "scripts" / "evaluation"))
import ai_contracts  # noqa: E402
import biggest_change  # noqa: E402

BUNDLE = json.loads((ai_contracts.CONTRACTS / "examples" / "evidence-bundle.l3-delay.json").read_text(encoding="utf-8"))


def signal(baseline, current):
    return {"baseline": baseline, "current": current, "max": current, "status": "ok"}


class BiggestChange(unittest.TestCase):
    def setUp(self):
        self.bundle = copy.deepcopy(BUNDLE)

    def named(self):
        result = biggest_change.analyze(self.bundle)
        self.assertEqual(ai_contracts.result_errors(result, self.bundle), [])
        return [s["id"] for s in result["suspects"]], result

    def quiet_l3(self):
        for probe in self.bundle["links"][1]["probes"]:
            probe["latency_ms"] = signal(0.4, 0.9)

    def test_the_link_with_the_delay(self):
        names, result = self.named()
        # The time in the database went from 1.187 to 2.48 ms, so it is second.
        self.assertEqual(names[:2], ["L3", "database"])
        self.assertEqual((result["layer"]["value"], result["suspects"][0]["evidence"][0]["pointer"]),
                         ("network", "/links/1/probes/0/latency_ms"))

    def test_a_dead_dns_server(self):
        self.quiet_l3()
        self.bundle["service_probes"]["dns"]["success_pct"] = signal(100, 0)
        self.assertEqual(self.named()[0][0], "dns")

    def test_a_stopped_container(self):
        self.quiet_l3()
        self.bundle["nodes"][3]["container_up"] = signal(1, 0)
        self.assertEqual(self.named()[0][0], "checkout")

    def test_the_symptom_blames_nobody(self):
        self.quiet_l3()
        self.bundle["service_probes"]["http_uptime"]["duration_ms"] = signal(1, 900)
        self.bundle["db_calls"]["server_ms"]["current"]["p95"] = 1.0
        for node in self.bundle["nodes"]:
            node["cpu_pct"] = signal(5, 5)
        names, result = self.named()
        self.assertEqual((names, result["status"]), ([], "insufficient_evidence"))

    def test_missing_values_are_skipped(self):
        for probe in self.bundle["links"][1]["probes"]:
            probe["latency_ms"] = {"baseline": 0.4, "current": None, "max": None, "status": "no_data"}
        self.assertNotIn("L3", self.named()[0])


if __name__ == "__main__":
    unittest.main()
