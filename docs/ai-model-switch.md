# AI model: default, plan B, and how to switch

Checked on 2026-12-24. Decision: D-081. All candidates: `ai-model-shortlist.md`.

## The choice

| | Default | Plan B |
|---|---|---|
| Model | `gemini-3.5-flash-lite` | `gemini-4-hydrogen` |
| Tried by us (one example bundle) | Valid 4 of 4, right first suspect, 12 to 15 s | Only 503 "high demand", so no answer seen yet |
| Free requests a day | About 500 | About 20 |
| Price per 1M tokens (in / out) | $0.30 / $2.50 | $1.50 / $7.50 |
| One batch (28 calls), if paid | About $0.35 | About $1.18 |
| Reasoning | Weaker | Clearly stronger in public benchmarks |

**Why Flash-Lite first:** one evaluation batch is 28 calls, which does not fit in about 20 free requests a day, and every new incident is one more call.

The free limits come from a [third-party page](https://www.scriptbyai.com/gemini-api-free-tier-limits/), because Google shows them only in the account. **Check the rate-limit page in AI Studio before a batch.** The batch costs are estimates.

**Not chosen: `gemini-4-neon`.** It is stronger, but it has no free tier, costs twice as much as Hydrogen, and takes about 64 s on average in [public tests](https://artificialanalysis.ai/models/comparisons/gemini-4-neon-vs-gemini-4-hydrogen) with thinking level `high`. We stop waiting after 55 s.

## When to use plan B

Before the evaluation, run the default model on the 13 real bundles of the "Incident check" run 51132528009. Switch if the first suspect is often wrong or answers are often invalid. The team decides how many errors are too many.

The workflow **AI model trial** does this on GitHub:

1. Add the repository secret `AI_MODEL_API_KEY` once: Settings, Secrets and variables, Actions.
2. Actions, **AI model trial**, **Run workflow**. An empty model name means the default; `gemini-4-hydrogen` tries plan B on the same incidents.
3. The tables on the run's summary page compare the rules and the AI with the injected faults, one group of faults per table set.

- Plan B needs billing for a batch: set it up in AI Studio, for the project of the key.
- **Do not switch in the middle of an evaluation.** One batch is one model and one prompt. After a switch, run the whole batch again, in a new folder.

- Before a batch, set `ANALYSIS_AUTO_ANALYZERS=rules` in `.env` and restart the back-end. Otherwise the AI is asked twice about every incident: once live and once by the batch.

## Switch to another Gemini model (no code)

1. In `.env`, in the repository root:

   ```
   AI_MODEL=gemini-4-hydrogen
   ```

2. Restart only the AI service:

   ```bash
   docker compose up -d ai-service
   ```

3. Check that `model` is the new name:

   ```bash
   docker compose exec ai-service wget -qO- http://127.0.0.1:8000/health
   ```

   `model: null` means that `AI_MODEL_API_KEY` is empty.

4. As admin, open an incident and press **Run** under "AI analysis". The model name is under the answer.

To go back, put the old name in `.env` and repeat steps 2 to 4. Old answers stay in the database, each with its model name.

`AI_MODEL` in your own `.env` wins over the default, so check that line if you still see the old model.

## Change the default for everyone

| File | What to change |
|---|---|
| `ai-service/pathlens_ai/config.py` | `DEFAULT_MODEL` |
| `compose.yaml`, service `ai-service` | The name after `:-` in `AI_MODEL` |
| `.env.example` | `AI_MODEL` |
| `ai-service/tests/test_gemini.py` | `test_defaults_and_empty_values` |
| `ai-service/README.md`, this file, `decisions.md` | The name and the reason |

## Switch to a slower model

Each step must wait longer than the one before it. Change all three:

| Now | Where |
|---|---|
| 55 s | `AI_MODEL_TIMEOUT_S` in `.env` |
| 60 s | `AiService:TimeoutSeconds` of the back-end: add `AiService__TimeoutSeconds` to the service `backend` in `compose.yaml` |
| 75 s | `proxy_read_timeout` in `frontend/nginx.conf`, then rebuild the front-end image |

The thinking level is `THINKING_LEVEL` in `ai-service/pathlens_ai/gemini.py`. Changing it changes the answers, so it needs a new batch too.

## Switch to another provider (code)

For example GPT or Claude. The back-end, the database and the UI do not change.

1. Add a client next to `ai-service/pathlens_ai/gemini.py`: a class with `name` and `complete(system, user)`, as in `model.py`. It returns the text of the answer and raises the errors of `model.py`.
2. Send the answer schema in the form that the provider accepts. `ANSWER_SCHEMA` in `gemini.py` is the Gemini form.
3. Create the new class in `configured_model` in `config.py`. `AI_MODEL_API_KEY` then holds the key of that provider.
4. Add tests like those in `ai-service/tests/test_gemini.py`.
