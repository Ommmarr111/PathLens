# AI Analysis Service

Takes one evidence bundle and returns one analysis result. Python, its own container, owner Raghad (AI-4, AI-5). Design: Phase 2 Technical Baseline §4.6 and Guidelines Phase 2 Addendum §10.

**State:** connected to Gemini, by default `gemini-3.5-flash-lite`; plan B is `gemini-4-hydrogen` (why, and how to switch: `docs/ai-model-switch.md`). First real run on 2026-12-24, with the example bundle: `gemini-3.5-flash-lite` gave a valid answer with the right first suspect (L3) in 13.5 s. `gemini-4-hydrogen` answered 503 "high demand" every time, so it has not given an answer yet. The back-end calls it for every new incident, and for `POST /api/analysis` with `analyzer: ai`.

## Settings

| Variable | Default | Note |
|---|---|---|
| `AI_MODEL_API_KEY` | empty | From https://aistudio.google.com/api-keys, in `.env` only. Empty: `POST /v1/analyze` answers 503 `model_not_configured` |
| `AI_MODEL` | `gemini-3.5-flash-lite` | Any Gemini text model with structured outputs. Plan B: `gemini-4-hydrogen` |
| `AI_MODEL_TIMEOUT_S` | 55 | Below the 60 s that the back-end waits (`AiService:TimeoutSeconds`) |

The thinking level is fixed in `gemini.py` (`high`). Changing it changes the answers, like a new prompt.

## API

Internal: only the back-end calls it, on the management network. No port is published. The shape is a proposal until Omar confirms it (BE-10).

| Call | Answer |
|---|---|
| `GET /health` | 200 `{"status": "ok", "model": "gemini-3.5-flash-lite", "prompt_version": "prompt-v1"}`. Also healthy without a key; then `model` is null |
| `POST /v1/analyze`, body = evidence bundle | 200 `{"valid", "errors", "result", "raw_output"}`, the same four fields as `Analysis` in `contracts/openapi-v1.1-draft.yaml` |

An answer that fails the checks is still a 200, with `valid: false` and the reasons in `errors`. It is never retried or repaired. `result` is null if the answer is not a JSON object, or holds something that JSON or the database cannot store (a NUL character, half a character, a number out of range); then `raw_output` holds the text (D-082).

| Error | `code` | When |
|---|---|---|
| 400 | `invalid_bundle` | Not JSON, or fails `ai_contracts.py bundle` |
| 503 | `model_not_configured` | No key |
| 503 | `model_rate_limited` | The provider refuses because of a rate limit or quota |
| 503 / 504 / 502 | `model_unavailable` / `model_timeout` / `model_error` | The provider cannot be reached / is too slow / answers with an error |

The model writes `status`, `layer`, `suspects` and `summary`. The service adds what the model cannot know: `schema_version`, `bundle_id`, `analyzer`, `produced_at` and `duration_ms`.

## Rules

- The checks are `scripts/ai_contracts.py` itself, so the service and the evaluation agree on what is valid.
- The model sees only the prompt and the bundle. The image has no scenario catalogue and no fault log.
- The prompt is `prompts/v1.md`, and its version is `analyzer.version`. A changed prompt is a new file and a new version, and after a batch both results are kept.
- Logs are JSON lines with bundle IDs, never bundles, answers or keys.

## Run it on stored bundles

Needs Python and a key, no Docker and no lab. Put `AI_MODEL_API_KEY=...` in `.env` in the repository root, then:

```bash
cd ai-service
python -m pathlens_ai.batch <folder with *.bundle.json>
```

It writes one `<name>.ai.json` per bundle, waits when the provider reports a rate limit, and continues where it stopped if you run it again. An invalid answer is kept and never asked for again. Next step: `scripts/evaluation/evaluate.py` (see `scripts/README.md`).

## Run and test

From the repository root:

```bash
pip install -r ai-service/requirements.txt
python3 -m unittest discover -s ai-service/tests
docker compose --profile no-lab up -d --build ai-service
docker compose exec ai-service wget -qO- http://127.0.0.1:8000/health
```
