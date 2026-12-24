"""The AI Analysis Service with fake models. Run from the repository root:
python3 -m unittest discover -s ai-service/tests
"""
import copy
import json
import logging
import pathlib
import sys
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "ai-service"))

from fastapi.testclient import TestClient  # noqa: E402

from pathlens_ai.analyzer import PROMPT, PROMPT_VERSION  # noqa: E402
from pathlens_ai.app import create_app  # noqa: E402
from pathlens_ai.logs import JsonFormatter  # noqa: E402
from pathlens_ai.model import ModelError, ModelRateLimited, ModelTimeout, ModelUnavailable  # noqa: E402

EXAMPLES = ROOT / "contracts" / "ai" / "examples"
BUNDLE = json.loads((EXAMPLES / "evidence-bundle.l3-delay.json").read_text(encoding="utf-8"))
RULES_RESULT = json.loads((EXAMPLES / "analysis-result.l3-delay.rules.json").read_text(encoding="utf-8"))
GOOD = {key: RULES_RESULT[key] for key in ("status", "layer", "suspects", "summary")}


class FakeModel:
    name = "fake-model-1"

    def __init__(self, answer):
        self.answer = answer
        self.calls = []

    def complete(self, system, user):
        self.calls.append((system, user))
        if isinstance(self.answer, Exception):
            raise self.answer
        return self.answer if isinstance(self.answer, str) else json.dumps(self.answer)


def ask(answer, bundle=BUNDLE):
    model = FakeModel(answer)
    return TestClient(create_app(model)).post("/v1/analyze", json=bundle), model


class WithoutAModel(unittest.TestCase):
    def test_healthy(self):
        response = TestClient(create_app(None)).get("/health")
        self.assertEqual((response.status_code, response.json()),
                         (200, {"status": "ok", "model": None, "prompt_version": PROMPT_VERSION}))

    def test_analyze_says_that_no_model_is_configured(self):
        response = TestClient(create_app(None)).post("/v1/analyze", json=BUNDLE)
        self.assertEqual((response.status_code, response.json()["code"]), (503, "model_not_configured"))


class BadBundles(unittest.TestCase):
    def test_not_json(self):
        response = TestClient(create_app(FakeModel(GOOD))).post("/v1/analyze", content=b"{")
        self.assertEqual((response.status_code, response.json()["code"]), (400, "invalid_bundle"))

    def test_ground_truth_in_the_bundle_is_refused_before_the_model_sees_it(self):
        response, model = ask(GOOD, {**BUNDLE, "fault_type": "link_delay"})
        self.assertEqual(response.status_code, 400)
        self.assertIn("fault_type", response.json()["errors"][0])
        self.assertEqual(model.calls, [])


class Answers(unittest.TestCase):
    def invalid(self, answer, text):
        response, model = ask(answer)
        body = response.json()
        self.assertEqual(response.status_code, 200)
        self.assertFalse(body["valid"])
        self.assertIn(text, " ".join(body["errors"]))
        self.assertEqual(len(model.calls), 1, "an invalid answer is never retried")
        return body

    def test_good_answer(self):
        response, model = ask(GOOD)
        body = response.json()
        self.assertEqual((response.status_code, body["valid"], body["errors"], body["raw_output"]), (200, True, [], None))
        self.assertEqual(body["result"]["bundle_id"], BUNDLE["bundle_id"])
        self.assertEqual(body["result"]["analyzer"],
                         {"kind": "ai", "name": "pathlens-ai", "version": PROMPT_VERSION, "model": "fake-model-1"})
        self.assertEqual({key: body["result"][key] for key in GOOD}, GOOD)
        self.assertEqual(model.calls[0][0], PROMPT)
        self.assertEqual(json.loads(model.calls[0][1]), BUNDLE)

    def test_refusal(self):
        response, _ = ask({"status": "insufficient_evidence", "layer": {"value": None, "confidence": 0},
                           "suspects": [], "summary": "The probes are missing."})
        self.assertTrue(response.json()["valid"], response.json()["errors"])

    def test_text_that_is_not_a_json_object_is_kept_raw(self):
        for raw in ("The cause is L3.", "```json\n" + json.dumps(GOOD) + "\n```", "[]", '{"confidence": NaN}', ""):
            with self.subTest(raw=raw[:20]):
                body = self.invalid(raw, "not a JSON object")
                self.assertEqual((body["result"], body["raw_output"]), (None, raw))

    def test_missing_field(self):
        answer = {key: value for key, value in GOOD.items() if key != "suspects"}
        self.assertNotIn("suspects", self.invalid(answer, "suspects")["result"])

    def test_suspect_that_is_not_a_candidate(self):
        answer = copy.deepcopy(GOOD)
        answer["suspects"][0]["id"] = "L99"
        body = self.invalid(answer, "L99 is not a candidate")
        self.assertEqual(body["result"]["suspects"][0]["id"], "L99")

    def test_pointer_that_does_not_exist(self):
        answer = copy.deepcopy(GOOD)
        answer["suspects"][0]["evidence"][0]["pointer"] = "/links/99/probes"
        self.invalid(answer, "/links/99/probes does not exist")

    def test_model_may_not_set_the_service_fields(self):
        self.invalid({**GOOD, "duration_ms": 1}, "duration_ms is set by the service")


class ModelFailures(unittest.TestCase):
    def test_status_codes(self):
        for error, status, code in ((ModelUnavailable(), 503, "model_unavailable"),
                                    (ModelRateLimited(), 503, "model_rate_limited"),
                                    (ModelTimeout(), 504, "model_timeout"), (ModelError(), 502, "model_error")):
            with self.subTest(code=code):
                response, _ = ask(error)
                self.assertEqual((response.status_code, response.json()["code"]), (status, code))

    def test_the_provider_message_is_neither_logged_nor_returned(self):
        with self.assertLogs("pathlens_ai") as logs:
            response, _ = ask(ModelError("key sk-secret refused"))
        lines = "".join(JsonFormatter().format(record) for record in logs.records)
        self.assertIn(BUNDLE["bundle_id"], lines)
        self.assertNotIn("sk-secret", lines + response.text)


class PromptAndImage(unittest.TestCase):
    def test_the_prompt_holds_no_scenario_and_no_answer(self):
        catalogue = json.loads((ROOT / "contracts" / "ai" / "scenario-catalogue.json").read_text(encoding="utf-8"))
        names = [s["scenario_id"] for s in catalogue["scenarios"]] + [f["fault_type"] for f in catalogue["fault_types"]]
        for word in names + ["fault_log", "netem", "iperf", "inject", "L2", "L3", "R1:"]:
            self.assertNotIn(word, PROMPT)

    def test_the_prompt_knows_the_cpu_limit_of_the_lab(self):
        # The bundle does not hold the limit. If it changes, the prompt needs a new version (D-065, D-087).
        limits = [l.strip() for l in (ROOT / "lab" / "compose.yaml").read_text(encoding="utf-8").splitlines() if l.strip().startswith("cpus:")]
        self.assertEqual(limits, ["cpus: 0.5", "cpus: 0.5"])
        self.assertIn("at most half a core", PROMPT)

    def test_the_image_gets_no_ground_truth(self):
        copied = [l for l in (ROOT / "ai-service" / "Dockerfile").read_text().splitlines() if l.startswith("COPY")]
        self.assertEqual([l for l in copied if "contracts/" in l], ["COPY contracts/ai/*.schema.json contracts/ai/"])

    def test_a_log_line_is_one_json_object(self):
        record = logging.LogRecord("x", logging.INFO, "f", 1, "a\nb", None, None)
        self.assertEqual(json.loads(JsonFormatter().format(record))["message"], "a\nb")


if __name__ == "__main__":
    unittest.main()
