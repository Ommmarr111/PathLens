"""One analysis: prompt and bundle to the model, its answer checked and returned as it is."""
import json
import math
import pathlib
import re
import time
from datetime import datetime, timezone

from .contracts import result_errors
from .model import Model

ANALYZER_NAME = "pathlens-ai"
PROMPT_VERSION = "prompt-v1"
PROMPT = (pathlib.Path(__file__).resolve().parents[1] / "prompts" / "v1.md").read_text(encoding="utf-8")

# Text that UTF-8 or PostgreSQL cannot hold: NUL and half a surrogate pair.
_NO_TEXT = re.compile("[\x00\ud800-\udfff]")


def _not_json(constant):
    raise ValueError(f"{constant} is not JSON")


def parse_answer(raw):
    """The JSON object in raw, or None. No repair: text around the JSON or a code fence makes the answer invalid."""
    try:
        answer = json.loads(raw, parse_constant=_not_json)
    except (ValueError, RecursionError):
        return None
    return answer if isinstance(answer, dict) else None


def _storable(answer):
    """Whether every text and number in the answer can be sent on and stored as JSON."""
    try:
        return _all_storable(answer)
    except RecursionError:
        return False


def _all_storable(value):
    if isinstance(value, dict):
        return all(_all_storable(key) and _all_storable(item) for key, item in value.items())
    if isinstance(value, list):
        return all(_all_storable(item) for item in value)
    if isinstance(value, str):
        return not _NO_TEXT.search(value)
    return not isinstance(value, float) or math.isfinite(value)


def analyze(bundle, model: Model):
    """The answer in the shape of Analysis in the OpenAPI draft: valid, errors, result, raw_output.

    A wrong answer is returned with valid false and its errors, never retried or repaired (Phase 2 Baseline §4.6).
    """
    started = time.perf_counter()
    raw = model.complete(PROMPT, json.dumps(bundle, separators=(",", ":"), ensure_ascii=False))
    duration_ms = round((time.perf_counter() - started) * 1000, 3)

    answer = parse_answer(raw)
    if answer is None or not _storable(answer):
        error = "answer: not a JSON object" if answer is None else "answer: holds something that cannot be stored (NUL, half a character, a number out of range or too many levels)"
        # Only what cannot be stored is replaced, so the answer is kept and counts as invalid.
        return {"valid": False, "errors": [error], "result": None, "raw_output": _NO_TEXT.sub("\ufffd", raw)}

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
