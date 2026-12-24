"""Google Gemini through the Interactions API (AI-5). Docs: https://ai.google.dev/gemini-api/docs/structured-output"""
import logging

import httpx

from .model import ModelError, ModelRateLimited, ModelTimeout, ModelUnavailable

log = logging.getLogger("pathlens_ai")

URL = "https://generativelanguage.googleapis.com/v1beta/interactions"
API_REVISION = "2026-05-20"
# The provider's default, written down so that it cannot change between batches. Changing it needs a new batch,
# like a changed prompt. There is no temperature: Gemini 4 models ignore it.
THINKING_LEVEL = "high"

_TEXT = {"type": "string"}
_NUMBER = {"type": "number"}
_LAYERS = {"type": "string", "enum": ["application", "database", "dns", "network"]}


def _object(**properties):
    return {"type": "object", "properties": properties, "required": list(properties), "additionalProperties": False}


# The fields that the model writes, in the part of JSON Schema that Gemini enforces. The full contract
# (contracts/ai/analysis-result.schema.json) has rules it ignores, so the answer is still checked afterwards.
ANSWER_SCHEMA = _object(
    status={"type": "string", "enum": ["ok", "insufficient_evidence"]},
    layer=_object(value={"anyOf": [_LAYERS, {"type": "null"}]}, confidence=_NUMBER),
    suspects={
        "type": "array",
        "maxItems": 3,
        "items": _object(
            rank={"type": "integer"},
            kind={"type": "string", "enum": ["link", "node"]},
            id=_TEXT,
            layer=_LAYERS,
            confidence=_NUMBER,
            evidence={"type": "array", "minItems": 1, "maxItems": 10, "items": _object(pointer=_TEXT, observation=_TEXT)},
            explanation=_TEXT,
        ),
    },
    summary=_TEXT,
)


class GeminiModel:
    def __init__(self, name, api_key, timeout_s, transport=None):
        self.name = name
        # retries=1: one more try if the connection cannot be made (Phase 2 Baseline §4.6). An answer, good or bad,
        # is never asked for again.
        self._client = httpx.Client(
            headers={"x-goog-api-key": api_key, "Api-Revision": API_REVISION},
            timeout=httpx.Timeout(timeout_s, connect=5),
            transport=transport or httpx.HTTPTransport(retries=1),
        )

    def complete(self, system, user):
        # store false: Google does not keep the interaction for later retrieval.
        body = {
            "model": self.name,
            "system_instruction": system,
            "input": user,
            "generation_config": {"thinking_level": THINKING_LEVEL},
            "response_format": {"type": "text", "mime_type": "application/json", "schema": ANSWER_SCHEMA},
            "store": False,
        }
        try:
            response = self._client.post(URL, json=body)
        except httpx.TimeoutException as e:
            raise ModelTimeout(type(e).__name__) from None
        except httpx.HTTPError as e:
            raise ModelUnavailable(type(e).__name__) from None

        if response.status_code == 429:
            raise ModelRateLimited("rate limit", 429)
        if response.status_code in (500, 502, 503, 504):
            raise ModelUnavailable("provider error", response.status_code)
        if response.status_code != 200:
            raise ModelError("provider error", response.status_code)
        try:
            return self._text(response.json())
        except (ValueError, KeyError, TypeError, AttributeError):
            raise ModelError("unexpected reply", 200) from None

    def _text(self, interaction):
        # incomplete: the answer was cut off. It is still the model's answer, so it is returned and counts as invalid.
        if interaction["status"] not in ("completed", "incomplete"):
            raise ModelError(f"interaction {interaction['status']}", 200)
        usage = interaction.get("usage") or {}
        log.info("Model answered", extra={"fields": {
            "model": self.name, "status": interaction["status"], "input_tokens": usage.get("total_input_tokens"),
            "output_tokens": usage.get("total_output_tokens"), "thought_tokens": usage.get("total_thought_tokens")}})
        outputs = [step for step in interaction["steps"] if step["type"] == "model_output"]
        if not outputs:
            return ""
        return "".join(part["text"] for part in outputs[-1]["content"] if part["type"] == "text")
