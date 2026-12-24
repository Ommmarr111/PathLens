"""One analysis: prompt and bundle to the model, its answer checked and returned as it is."""
import json
import pathlib
import time
from datetime import datetime, timezone

from .contracts import result_errors
from .model import Model

ANALYZER_NAME = "pathlens-ai"
PROMPT_VERSION = "prompt-v1"
PROMPT = (pathlib.Path(__file__).resolve().parents[1] / "prompts" / "v1.md").read_text(encoding="utf-8")


def _not_json(constant):
    raise ValueError(f"{constant} is not JSON")


def parse_answer(raw):
    """The JSON object in raw, or None. No repair: text around the JSON or a code fence makes the answer invalid."""
    try:
        answer = json.loads(raw, parse_constant=_not_json)
    except (ValueError, RecursionError):
        return None
    return answer if isinstance(answer, dict) else None


def analyze(bundle, model: Model):
    """The answer in the shape of Analysis in the OpenAPI draft: valid, errors, result, raw_output.

    A wrong answer is returned with valid false and its errors, never retried or repaired (Phase 2 Baseline §4.6).
    """
    started = time.perf_counter()
    raw = model.complete(PROMPT, json.dumps(bundle, separators=(",", ":"), ensure_ascii=False))
    duration_ms = round((time.perf_counter() - started) * 1000, 3)

    answer = parse_answer(raw)
    if answer is None:
        return {"valid": False, "errors": ["answer: not a JSON object"], "result": None, "raw_output": raw}

    # Facts about the call, which the model cannot know. The diagnosis itself is the model's, untouched.
    facts = {
        "schema_version": "1.0",
        "bundle_id": bundle["bundle_id"],
        "analyzer": {"kind": "ai", "name": ANALYZER_NAME, "version": PROMPT_VERSION, "model": model.name},
        "produced_at": datetime.now(timezone.utc).isoformat(timespec="milliseconds").replace("+00:00", "Z"),
        "duration_ms": duration_ms,
    }
    errors = [f"answer: {key} is set by the service, not by the model" for key in facts if key in answer]
    result = {**answer, **facts}
    errors += result_errors(result, bundle)
    return {"valid": not errors, "errors": errors, "result": result, "raw_output": None}
