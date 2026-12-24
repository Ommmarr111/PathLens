# AI Analysis Service

Takes one evidence bundle and returns one analysis result. Python, its own container, owner Raghad (AI-4). Design: Phase 2 Technical Baseline §4.6 and Guidelines Phase 2 Addendum §10.

**State:** the skeleton works, but no model is connected yet. The model is chosen in AI-2 (`docs/ai-model-shortlist.md`) and connected in AI-5. Until then `POST /v1/analyze` checks the bundle and answers 503 `model_not_configured`.

## API

Internal: only the back-end calls it, on the management network. No port is published. The shape is a proposal until Omar confirms it (BE-10).

| Call | Answer |
|---|---|
| `GET /health` | 200 `{"status": "ok", "model": null, "prompt_version": "prompt-v1"}`. Also healthy without a model |
| `POST /v1/analyze`, body = evidence bundle | 200 `{"valid", "errors", "result", "raw_output"}`, the same four fields as `Analysis` in `contracts/openapi-v1.1-draft.yaml` |

An answer that fails the checks is still a 200, with `valid: false` and the reasons in `errors`. It is never retried or repaired. `result` is null only if the answer is not a JSON object; then `raw_output` holds the text.

| Error | `code` | When |
|---|---|---|
| 400 | `invalid_bundle` | Not JSON, or fails `ai_contracts.py bundle` |
| 503 | `model_not_configured` | No model yet |
| 503 / 504 / 502 | `model_unavailable` / `model_timeout` / `model_error` | The provider cannot be reached / is too slow / answers with an error |

The model writes `status`, `layer`, `suspects` and `summary`. The service adds what the model cannot know: `schema_version`, `bundle_id`, `analyzer`, `produced_at` and `duration_ms`.

## Rules

- The checks are `scripts/ai_contracts.py` itself, so the service and the evaluation agree on what is valid.
- The model sees only the prompt and the bundle. The image has no scenario catalogue and no fault log.
- The prompt is `prompts/v1.md`, and its version is `analyzer.version`. A changed prompt is a new file and a new version, and after a batch both results are kept.
- Logs are JSON lines with bundle IDs, never bundles, answers or keys.

## Run and test

From the repository root:

```bash
pip install -r ai-service/requirements-dev.txt
python3 -m unittest discover -s ai-service/tests
docker compose --profile no-lab up -d --build ai-service
docker compose exec ai-service wget -qO- http://127.0.0.1:8000/health
```
