"""The Gemini client against a fake provider, the settings and the batch run: no key, no network. Run from the
repository root: python3 -m unittest discover -s ai-service/tests
"""
import contextlib
import io
import json
import pathlib
import sys
import tempfile
import unittest

import httpx

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "ai-service"))

from pathlens_ai import batch  # noqa: E402
from pathlens_ai.analyzer import PROMPT_VERSION, analyze  # noqa: E402
from pathlens_ai.config import configured_model  # noqa: E402
from pathlens_ai.gemini import ANSWER_SCHEMA, URL, GeminiModel  # noqa: E402
from pathlens_ai.model import ModelError, ModelRateLimited, ModelTimeout, ModelUnavailable  # noqa: E402

CONTRACTS = ROOT / "contracts" / "ai"
BUNDLE = json.loads((CONTRACTS / "examples" / "evidence-bundle.l3-delay.json").read_text(encoding="utf-8"))
RULES_RESULT = json.loads((CONTRACTS / "examples" / "analysis-result.l3-delay.rules.json").read_text(encoding="utf-8"))
GOOD = json.dumps({key: RULES_RESULT[key] for key in ("status", "layer", "suspects", "summary")})


def interaction(text=GOOD, status="completed"):
    """The reply of the documentation, with a thought step before the answer."""
    return {"id": "v1_x", "object": "interaction", "model": "gemini-4-hydrogen", "status": status,
            "steps": [{"type": "thought", "signature": "abc"},
                      {"type": "model_output", "content": [{"type": "text", "text": text}]}],
            "usage": {"total_input_tokens": 7000, "total_output_tokens": 900, "total_thought_tokens": 1500}}


def gemini(reply):
    """A GeminiModel whose provider is reply(request), and the requests it got."""
    requests = []

    def handler(request):
        requests.append(request)
        answer = reply(request) if callable(reply) else reply
        return answer if isinstance(answer, httpx.Response) else httpx.Response(200, json=answer)

    return GeminiModel("gemini-4-hydrogen", "test-key", 55, httpx.MockTransport(handler)), requests


def raises(error):
    def reply(request):
        raise error
    return reply


class Gemini(unittest.TestCase):
    def test_the_answer_becomes_a_valid_result(self):
        model, requests = gemini(interaction())
        answer = analyze(BUNDLE, model)
        self.assertEqual((answer["valid"], answer["errors"]), (True, []))
        self.assertEqual(answer["result"]["analyzer"]["model"], "gemini-4-hydrogen")
        self.assertEqual(len(requests), 1)

    def test_an_answer_that_cannot_be_stored_is_kept_as_invalid(self):
        number = GOOD.replace('"confidence": 0.', '"confidence": 1e999, "x": 0.', 1)
        summary = json.dumps({**json.loads(GOOD), "summary": "SUMMARY"})
        deep = "[" * 2000 + "]" * 2000
        for text in (number, summary.replace("SUMMARY", "a\\u0000b"), summary.replace("SUMMARY", "a\\ud800b"), f'{{"a": {deep}}}'):
            with self.subTest(text=text[:40]):
                answer = analyze(BUNDLE, gemini(interaction(text))[0])
                self.assertEqual((answer["valid"], answer["result"], answer["raw_output"]), (False, None, text))
        for text in ("a\x00b", "a\ud800b"):
            # As bytes, because httpx cannot write half a character itself.
            reply = httpx.Response(200, content=json.dumps(interaction(text)).encode("ascii"))
            answer = analyze(BUNDLE, gemini(reply)[0])
            self.assertEqual((answer["valid"], answer["raw_output"]), (False, "a\ufffdb"))
            json.dumps(answer, ensure_ascii=False).encode("utf-8")

    def test_an_emoji_is_a_normal_character(self):
        text = json.dumps({**json.loads(GOOD), "summary": "slow \U0001f600"})
        self.assertIn("\\ud83d", text)
        self.assertTrue(analyze(BUNDLE, gemini(interaction(text))[0])["valid"])

    def test_the_request(self):
        model, requests = gemini(interaction())
        model.complete("the prompt", "the bundle")
        request, body = requests[0], json.loads(requests[0].content)
        self.assertEqual((request.method, str(request.url)), ("POST", URL))
        self.assertEqual(request.headers["x-goog-api-key"], "test-key")
        self.assertNotIn("test-key", str(request.url) + request.content.decode())
        self.assertEqual((body["system_instruction"], body["input"], body["store"]), ("the prompt", "the bundle", False))
        self.assertEqual(body["response_format"]["schema"], ANSWER_SCHEMA)
        self.assertNotIn("temperature", body["generation_config"])

    def test_a_cut_off_answer_is_invalid_not_an_error(self):
        model, _ = gemini(interaction(GOOD[:100], "incomplete"))
        answer = analyze(BUNDLE, model)
        self.assertEqual((answer["valid"], answer["raw_output"]), (False, GOOD[:100]))

    def test_an_empty_answer_is_invalid(self):
        model, _ = gemini({**interaction(), "steps": []})
        self.assertEqual((analyze(BUNDLE, model)["valid"], analyze(BUNDLE, model)["raw_output"]), (False, ""))

    def test_failures(self):
        cases = [(httpx.Response(429, text="quota"), ModelRateLimited), (httpx.Response(503), ModelUnavailable),
                 (httpx.Response(403, text="bad key test-key"), ModelError), (httpx.Response(200, text="<html>"), ModelError),
                 (httpx.Response(200, json=[]), ModelError), (interaction(status="failed"), ModelError),
                 (raises(httpx.ReadTimeout("slow")), ModelTimeout), (raises(httpx.ConnectError("down")), ModelUnavailable)]
        for reply, expected in cases:
            with self.subTest(expected=expected.__name__, reply=str(reply)[:40]):
                model, requests = gemini(reply)
                with self.assertRaises(ModelError) as caught:
                    model.complete("p", "b")
                self.assertIs(type(caught.exception), expected)
                self.assertNotIn("test-key", str(caught.exception))
                self.assertEqual(len(requests), 1)

    def test_the_schema_has_the_fields_and_names_of_the_contract(self):
        contract = json.loads((CONTRACTS / "analysis-result.schema.json").read_text(encoding="utf-8"))
        suspect, mine = contract["$defs"]["Suspect"], ANSWER_SCHEMA["properties"]["suspects"]["items"]
        self.assertEqual(set(mine["required"]), set(suspect["required"]))
        self.assertEqual(mine["properties"]["kind"]["enum"], suspect["properties"]["kind"]["enum"])
        self.assertEqual(mine["properties"]["layer"]["enum"], suspect["properties"]["layer"]["enum"])
        self.assertEqual(ANSWER_SCHEMA["properties"]["status"]["enum"], contract["properties"]["status"]["enum"])
        service = {"schema_version", "bundle_id", "analyzer", "produced_at", "duration_ms"}
        self.assertEqual(set(ANSWER_SCHEMA["required"]), set(contract["required"]) - service)


class Settings(unittest.TestCase):
    def test_no_key_no_model(self):
        self.assertIsNone(configured_model({}))
        self.assertIsNone(configured_model({"AI_MODEL_API_KEY": " "}))

    def test_defaults_and_empty_values(self):
        for env in ({}, {"AI_MODEL": "", "AI_MODEL_TIMEOUT_S": ""}):
            self.assertEqual(configured_model({"AI_MODEL_API_KEY": "k", **env}).name, "gemini-3.5-flash-lite")
        self.assertEqual(configured_model({"AI_MODEL_API_KEY": "k", "AI_MODEL": "gemini-4-hydrogen"}).name,
                         "gemini-4-hydrogen")

    def test_env_file(self):
        with tempfile.TemporaryDirectory() as folder:
            path = pathlib.Path(folder) / ".env"
            path.write_text('OTHER=x\n# AI_MODEL=no\nAI_MODEL_API_KEY="abc="\nAI_MODEL=\n', encoding="utf-8")
            self.assertEqual(batch.env_file_settings(path), {"AI_MODEL_API_KEY": "abc=", "AI_MODEL": ""})
            self.assertEqual(batch.env_file_settings(path.with_name("none")), {})


class Batch(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.folder = pathlib.Path(temporary.name)
        for name in ("a", "b"):
            (self.folder / f"{name}.bundle.json").write_text(json.dumps(BUNDLE), encoding="utf-8")

    def run_batch(self, reply):
        model, requests = gemini(reply)
        waits, out = [], io.StringIO()
        with contextlib.redirect_stdout(out):
            missing = batch.run(self.folder, model, waits.append)
        return missing, requests, waits, out.getvalue()

    def answers(self):
        return sorted(p.name for p in self.folder.glob("*") if not p.name.endswith(".bundle.json"))

    def test_every_bundle_gets_one_answer_and_a_second_run_asks_nothing(self):
        missing, requests, _, _ = self.run_batch(interaction())
        self.assertEqual((missing, len(requests), self.answers()), (0, 2, ["a.ai.json", "b.ai.json"]))
        missing, requests, _, _ = self.run_batch(interaction())
        self.assertEqual((missing, len(requests)), (0, 0))

    def test_an_invalid_answer_is_kept_and_not_asked_again(self):
        missing, requests, waits, out = self.run_batch(interaction("L3 is slow"))
        self.assertEqual((missing, len(requests), waits), (0, 2, []))
        self.assertIn("BAD   a: invalid answer", out)
        self.assertEqual(json.loads((self.folder / "a.ai.json").read_text(encoding="utf-8"))["raw_output"], "L3 is slow")

    def test_a_rate_limit_is_waited_out(self):
        replies = iter([httpx.Response(429), httpx.Response(429), interaction(), interaction()])
        missing, _, waits, _ = self.run_batch(lambda request: next(replies))
        self.assertEqual((missing, waits), (0, [15, 30]))

    def test_an_outage_leaves_no_file(self):
        missing, requests, _, _ = self.run_batch(httpx.Response(503))
        self.assertEqual((missing, len(requests), self.answers()), (2, 8, []))

    def test_a_wrong_key_stops_the_batch(self):
        missing, requests, _, out = self.run_batch(httpx.Response(403))
        self.assertEqual((missing, len(requests)), (1, 1))
        self.assertIn("check the key", out)

    def test_answers_of_another_model_are_not_mixed(self):
        self.run_batch(interaction())
        model, _ = gemini(interaction())
        self.assertIsNone(batch.other_analyzer(self.folder, model))
        model.name = "gemini-3.5-flash-lite"
        self.assertIn(f"gemini-4-hydrogen, {PROMPT_VERSION}", batch.other_analyzer(self.folder, model))


if __name__ == "__main__":
    unittest.main()
