# Pilot results, Dec 25, 2026

GitHub run 51798377377, commit `1177072`. Criteria and expectations: [`../README.md`](../README.md), written before the run. Every number: [`results.md`](results.md). Evidence, answers, fault logs and witness notes: `part-1` to `part-3`.

**Both sets of criteria are met on this one network. That is no proof for other networks.**

| Criterion | Target | Result |
|---|---|---|
| Lab check | passes | 108 of 108 on all three machines |
| One-second values in the quiet time | 99 % | 100 % |
| Completed runs | 38 of 40 | 40 of 40 |
| Witness and fault log | agree | in all 40 runs, and nothing broken between them |
| Independence checks | pass | pass, with one note below |
| Right, of all faults | 80 % | 29 of 34, 85 % (range 70 to 94 %) |
| Right, when one part is named | 90 % | 29 of 29, 100 % (range 88 to 100 %) |
| False alarms in the control runs | 0 | 0 of 6 (range 0 to 39 %) |
| False alarms in the quiet time | 0 | 0 in 4.3 hours |

**Note.** The check for files inside the containers failed on GitHub, because its search was too wide. The image of the AI service holds `scenario-catalogue.schema.json`, the description of the format. That file names no scenario, target or cause, and the AI service was not asked in the pilot. The search is repaired in `independence.sh`.

## The five misses

| Run | What happened | Why |
|---|---|---|
| `delay-l22`, `down-l22` | No answer | The evidence has no entry for L22. The DNS check starts at the router beside the DNS server, so it does not cross L22 and says that DNS is healthy |
| `delay-15-l33`, `delay-15-l21` | No answer | The ping of the link went from 0.1 to 15 ms, and the database calls from 1 to 16 ms. The limit for a link is a rise of 20 ms |
| `burst-l21` | Not noticed | Bursts of 2 s slow the service check too little. The same happened on v6 with L3 |

All five were expected. The two runs with 2 % loss were found, which we had left open.

## What we did not expect

- **The simple comparison is right once more than the engine**, 30 against 29, because it also names the two weak delays. It is wrong twice, the engine never.
- **A broken link can look like a slow database.** In `down-l34` the waiting requests all arrived in the moment when the link came back, and the time inside the database rose from 0.5 to 84 ms. The evidence window reaches past the end of the fault. The engine still named L34 first; the simple comparison named the database.
- **Loss is noticed late:** 4 to 29 s after the start, against 0.2 to 15 s for all other faults.

## The same evidence with less data

The unchanged engine, run again on the stored evidence. With all data it gives the same answer as in the live run in 34 of 34 cases. A first look, not a pass mark. The router pings are left out here; when they are marked as missing, the engine refuses every time by design.

| What it may see | Engine: right, wrong, no answer | Simple: right, wrong, no answer |
|---|---|---|
| Everything | 29, 0, 4 | 30, 2, 1 |
| No router pings | 10, 1, 22 | 10, 16, 7 |
| Application and hosts only | 4, 1, 28 | 4, 21, 8 |

One more fault was not noticed, so each row adds up to 33 of 34. The one wrong answer of the engine is `down-l34`: it blames the database with a confidence of 1.
