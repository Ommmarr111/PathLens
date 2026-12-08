"""Tests for scripts/ai_contracts.py. Run from the repository root:
python3 -m unittest discover -s scripts/tests
"""
import copy
import json
import pathlib
import sys
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import ai_contracts  # noqa: E402

EXAMPLES = ROOT / "contracts" / "ai" / "examples"
BUNDLE = json.loads((EXAMPLES / "evidence-bundle.l3-delay.json").read_text())
RESULT = json.loads((EXAMPLES / "analysis-result.l3-delay.rules.json").read_text())
REFUSAL = json.loads((EXAMPLES / "analysis-result.insufficient-evidence.json").read_text())


def changed(document, change):
    document = copy.deepcopy(document)
    change(document)
    return document


class Examples(unittest.TestCase):
    def test_bundle_example_is_valid(self):
        self.assertEqual(ai_contracts.bundle_errors(BUNDLE), [])

    def test_rules_result_example_is_valid(self):
        self.assertEqual(ai_contracts.result_errors(RESULT, BUNDLE), [])

    def test_insufficient_evidence_example_is_valid(self):
        self.assertEqual(ai_contracts.result_errors(REFUSAL, BUNDLE), [])


class Bundle(unittest.TestCase):
    def assertError(self, bundle, text):
        errors = ai_contracts.bundle_errors(bundle)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_missing_value_is_null_not_zero_status_required(self):
        def drop_status(b):
            del b["links"][0]["utilisation"][0]["util_pct"]["status"]
        self.assertError(changed(BUNDLE, drop_status), "status")

    def test_candidate_without_evidence(self):
        self.assertError(
            changed(BUNDLE, lambda b: b["candidates"].append({"kind": "link", "id": "L9", "layer": "network"})),
            "link L9 has no entry in links",
        )

    def test_link_candidate_must_be_network(self):
        def wrong_layer(b):
            b["candidates"][0]["layer"] = "database"
        self.assertError(changed(BUNDLE, wrong_layer), "schema")

    def test_path_links_must_match_hops(self):
        def swap(b):
            b["paths"][1]["links"] = ["L5", "L3", "L2", "L6"]
        self.assertError(changed(BUNDLE, swap), "differ from the hops")

    def test_missing_pointer_must_exist(self):
        def bad_pointer(b):
            b["data_quality"]["missing"].append("/links/99/qdisc_drops_per_s")
        self.assertError(changed(BUNDLE, bad_pointer), "does not exist")

    def test_missing_pointer_cannot_be_ok(self):
        def ok_pointer(b):
            b["data_quality"]["missing"].append("/links/1/probes/0/latency_ms")
        self.assertError(changed(BUNDLE, ok_pointer), "has status ok")

    def test_estimated_source_has_no_outside_db_ms(self):
        def outside(b):
            b["db_calls"]["outside_db_ms"]["current"]["count"] = 5
        self.assertError(changed(BUNDLE, outside), "must be empty")

    def test_ground_truth_field_is_rejected(self):
        self.assertError(changed(BUNDLE, lambda b: b.update(fault="L3")), "schema")

    def test_node_reason_outside_health_reason_is_rejected(self):
        def reason(b):
            b["nodes"][0]["reachability"]["reasons"].append("router_is_sad")
        self.assertError(changed(BUNDLE, reason), "schema")

    def test_timestamp_that_is_not_date_time_is_rejected(self):
        self.assertError(changed(BUNDLE, lambda b: b.update(created_at="yesterday")), "schema")


class Result(unittest.TestCase):
    def assertError(self, result, text):
        errors = ai_contracts.result_errors(result, BUNDLE)
        self.assertTrue(any(text in e for e in errors), errors)

    def test_unknown_suspect(self):
        def invent(r):
            r["suspects"][0]["id"] = "L8"
        self.assertError(changed(RESULT, invent), "not a candidate")

    def test_wrong_layer_for_suspect(self):
        def wrong(r):
            r["suspects"][2]["layer"] = "application"
        self.assertError(changed(RESULT, wrong), "the bundle says database")

    def test_more_than_three_suspects(self):
        def four(r):
            r["suspects"].append(copy.deepcopy(r["suspects"][2]) | {"rank": 4})
        self.assertError(changed(RESULT, four), "schema")

    def test_confidence_must_not_increase(self):
        def up(r):
            r["suspects"][1]["confidence"] = 0.95
        self.assertError(changed(RESULT, up), "must not increase")

    def test_evidence_pointer_must_exist(self):
        def bad(r):
            r["suspects"][0]["evidence"][0]["pointer"] = "/links/1/probes/7/latency_ms"
        self.assertError(changed(RESULT, bad), "does not exist in the bundle")

    def test_layer_matches_rank_one(self):
        def other(r):
            r["layer"]["value"] = "database"
        self.assertError(changed(RESULT, other), "rank 1")

    def test_ok_needs_a_suspect(self):
        def empty(r):
            r["suspects"] = []
        self.assertError(changed(RESULT, empty), "schema")

    def test_ai_needs_a_model_name(self):
        def ai(r):
            r["analyzer"]["kind"] = "ai"
        self.assertError(changed(RESULT, ai), "schema")

    def test_bundle_id_must_match(self):
        self.assertError(changed(RESULT, lambda r: r.update(bundle_id="other")), "does not match")


if __name__ == "__main__":
    unittest.main()
