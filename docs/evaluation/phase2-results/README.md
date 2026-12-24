# Phase 2 evaluation: 28 faults, rules, AI and a simple comparison

Do PathLens and the AI find the cause of a fault that we put into the lab ourselves? Every number is in [`results.md`](results.md), as `scripts/evaluation/evaluate.py` wrote it.

## Result

28 runs on Dec 24, 2026: the 14 scenarios, each twice, in random order. All 28 completed.

| Detection | |
|---|---|
| Detected | 26 of 28 |
| Time to detect | 4.5 s median, 12.0 s longest |
| False alarms | 0, in about 3 h 45 min |

| On the 26 detected faults | Rules | AI | Simple comparison |
|---|---|---|---|
| First suspect right | 26 of 26 | 26 of 26 | 25 of 26 |
| Right one in the first 3 | 26 of 26 | 26 of 26 | 26 of 26 |
| Same answer in both repeats | 13 of 13 | 13 of 13 | 12 of 13 |
| Network blamed for a CPU or database fault | 0 of 4 | 0 of 4 | 0 of 4 |
| Invalid answers | 0 | 0 | 0 |
| Median time for an answer | 0.2 ms | 6.1 s | 0.1 ms |

- **The two misses** are both runs of the microburst on L3. Its bursts of 2 s slow the uptime probe too little to open an incident (known since D-074). Without an incident nobody is asked.
- **The one wrong answer** is the simple comparison on slow DNS: the pings on the link to the DNS host slowed down as well, and it blamed that link. Rules and AI know that a slow host does this.

## What it means, and what it does not

- **The AI is not more accurate than the rules here.** Both were right every time. The AI needs seconds instead of less than a millisecond, and a provider outside. What it adds is a free-text explanation; we did not measure how good that is.
- **The faults are clear.** Blaming whatever changed most is right 25 of 26 times. In this small lab, with one fault at a time, finding the component is not the hard part. The results do not show how any of the three does with weak faults, two faults at once or a larger network.
- **26 of 26 is not 100 % for ever.** With 26 cases, a true rate of about 89 % would still give a perfect score one time in 20.
- **The scenarios were not new to the analyzers.** The rule thresholds and prompt v2 were made with an earlier run of the same 14 scenarios in view (run 51132528009, D-074, D-087). These 28 runs are new measurements of known fault types.
- **No person took part.** The Proposal promises a comparison with a manual baseline. It was replaced by the simple comparison (D-086), so nothing here says that PathLens is faster or better than a person.

## One second against five minutes

The four microburst runs of the batch (NW-15), read from the same samples:

| Run | Link | Highest utilisation, every second | Highest 5-minute average | Slowest uptime probe |
|---|---|---|---|---|
| run-0002 | L2 | 100.1 % | 4.2 % | 171.1 ms |
| run-0018 | L2 | 100.2 % | 4.2 % | 188.0 ms |
| run-0021 | L3 | 100.1 % | 3.9 % | 51.9 ms |
| run-0028 | L3 | 100.0 % | 3.9 % | 47.5 ms |

Each burst fills the link, and a five-minute average shows it about 4 % busy. The chart is in [`../burst-resolution`](../burst-resolution/README.md).

## Setup

| | |
|---|---|
| Machine | One GitHub runner that did nothing else (D-088): 4 cores, Intel Xeon 6975P-C, 15 GiB memory, Docker 29.4.2 |
| Code | Commit `3d92a07` |
| Rules | `rules.json` 0.2.0 |
| AI | `gemini-3.5-flash-lite`, prompt v2, free tier. Asked once per incident, on the stored evidence, after the batch |
| Quiet time before each fault | 420 s |
| GitHub runs | Batch 51651318124, AI 51686032865 |

The bundles, the fault log and every answer are in the artifacts `evaluation-batch` and `ai-model-trial` of those two runs. **GitHub deletes them after about 90 days** (late March 2027), so download them once to keep them.

To repeat it: Actions, **Evaluation batch (NW-16)**, about 4 hours; then **AI model trial** with the ID of that run.
