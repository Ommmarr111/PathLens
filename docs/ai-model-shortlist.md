# AI model shortlist (AI-2)

> **Changed the same day (D-081):** the default is now `gemini-3.5-flash-lite`, and `gemini-4-hydrogen` is plan B. Reasons and how to switch: `ai-model-switch.md`. The text below is the first choice.

**Chosen on 2026-12-24 by Raghad: Gemini Hydrogen (`gemini-4-hydrogen`), on the free tier.** Prices and limits were read on the providers' own pages on 2026-12-24 (links below). They change often: check them again before paying.

## What the service needs

- **JSON that follows a schema.** An answer with a broken shape counts as invalid.
- **One batch without a rate limit:** 28 bundles (V28), and again after every prompt change.
- **A fixed model name,** because `analyzer.model` is part of the result.
- **A low price.** One call is about 8,000 tokens in and 4,000 out, thinking included [Assumption]. The example bundle is 10,700 characters, about 15,300 with 20 trace samples, and the prompt is 4,400. AI-5 measures the real numbers.

## Candidates

The cost of a batch is 28 calls at that size, at the standard price.

| Model | Price per 1M tokens (in / out) | One batch | Free use | Main limit |
|---|---|---|---|---|
| Gemini Hydrogen (`gemini-4-hydrogen`) | $1.50 / $7.50 | $1.18 | Yes | Free limits are shown only in the account; Google may use free-tier content to improve its products |
| Gemini 3.5 Flash-Lite (`gemini-3.5-flash-lite`) | $0.30 / $2.50 | $0.35 | Yes | As above; a simpler model |
| GPT-6 Luna (`gpt-6-luna`) | $0.10 / $0.50 | $0.08 | Not checked | Needs an account with billing [Assumption] |
| Claude Haiku 5.5 (`claude-haiku-5-5`) | $0.10 / $0.50 | $0.08 | Not checked | As above |
| GPT-OSS 120B on Groq (`openai/gpt-oss-120b`), open weights | $0.33 / $0.71 | $0.15 | Yes | Free plan: 8,000 tokens a minute and 200,000 a day. One call may not fit, and a batch needs about 336,000 |

All five can return JSON that follows a schema.

**Not on the list**

- **Llama:** Groq now offers Llama 3.1 and 3.3 to enterprise customers only. Other hosts were not checked.
- **A local model:** the laptop checked has 4 GB of GPU memory, which fits only small models [Assumption: too weak for this task]. The plan also puts a local model second (Execution Plan §8).

## Choice

1. **Gemini Hydrogen on the free tier.** It costs nothing, and the lab data is synthetic, so the free-tier data use is acceptable. First check in AI Studio that the account allows at least 28 requests a day at about 12,000 tokens each.
2. If the limits are too low, set `AI_MODEL=gemini-3.5-flash-lite`: same key, no code change. GPT-6 Luna and Claude Haiku 5.5 cost about $0.08 a batch, but need their own client.
3. **Try it before the evaluation.** Run prompt v1 on the real bundles of the "Incident check" run 51132528009 (13 of the 14 scenarios opened an incident) and look at invalid answers, first suspect, layer and time. This is a trial, not the evaluation: the model and the prompt are fixed before the NW-16 batch.

## Notes on the client (AI-5)

- `analysis-result.schema.json` cannot be sent as it is: providers support only a part of JSON Schema. For example, Gemini ignores `allOf` and Claude refuses `minimum` and `maximum`. `gemini.py` sends a simpler schema of the four fields the model writes; the service still runs the full checks.
- Gemini 4 models ignore `temperature`, so answers cannot be made repeatable that way. The thinking level is fixed instead, and the evaluation measures how often both repeats agree.
- The key comes from the environment only. It is never in the repository or the logs.

## Prompt v1

`ai-service/prompts/v1.md`, version `prompt-v1`. It explains the bundle, how to reason and the answer format. For a fair comparison it names no scenario, fault command or threshold (a test checks the names and commands).

It does say that a busy application host also raises `outside_db_ms`. That is what the field means (`contracts/ai/README.md`), and the rule engine knows it too, but it helps with Fault 7, so **the write-up should say so**. It was tried on the example bundle only.

## Prompt v2 (D-087)

`ai-service/prompts/v2.md` corrects what v1 said about the lab. v1 was compared with the measured values of the "Incident check" run 51132528009:

| Fault | What v1 said or left out | What was measured |
|---|---|---|
| 6, database overload | `outside_db_ms` is the network and the application's own work | It went from 1 to 192 ms because of the database host; `server_ms` only from 0.4 to 1.1 ms |
| 6 and 7, CPU | 100 % is one full core | The limit is half a core, so a saturated host reads 40 to 43 % |
| 5, slow DNS | A link's own signals changed: name the link | The ping on the link to `dns` went from 0.1 to 252 ms as well, because the host itself was slow |
| 5, DNS | Nothing about who uses DNS | checkout looks up the database name before it opens a connection; `db_calls` does not show that time |
| 5, DNS stopped | `container_up` is 1 or 0 | It is a share of the window: 0.17 |

These are facts about the lab that the rule engine already uses (D-065, D-074), so both analyzers now know the same. **The write-up should say so,** and that the 13 incidents of that run were seen while v2 was written: they are a trial, not the evaluation.

## Sources

- Gemini: [pricing](https://ai.google.dev/gemini-api/docs/pricing), [rate limits](https://ai.google.dev/gemini-api/docs/rate-limits), [structured output](https://ai.google.dev/gemini-api/docs/structured-output), [Interactions API](https://ai.google.dev/api/interactions-api), [thinking](https://ai.google.dev/gemini-api/docs/thinking), [troubleshooting](https://ai.google.dev/gemini-api/docs/troubleshooting), [terms](https://ai.google.dev/gemini-api/terms)
- OpenAI: [pricing](https://developers.openai.com/api/docs/pricing), [GPT-6 Luna](https://developers.openai.com/api/docs/models/gpt-6-luna)
- Claude: [Haiku 5.5](https://platform.claude.com/docs/en/models/haiku-5-5/overview), [schema rules](https://platform.claude.com/docs/en/build-with-claude/structured-outputs/schema-rules)
- Groq: [models and prices](https://console.groq.com/docs/models), [rate limits](https://console.groq.com/docs/rate-limits), [structured outputs](https://console.groq.com/docs/structured-outputs)
