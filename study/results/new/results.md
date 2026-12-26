# Results: new

Written by `study/score.py`: 12 networks, 96 faults, 24 control runs. Ranges are 95 %, the wider one of two calculations: over the runs and over the networks.

## Pass marks

| Measure | Pass mark | Result |  |
|---|---|---|---|
| Right, everything visible | at least 80 % | 91 of 96 (95 %, range 88 to 98 %) | passed |
| The same without the trace of our own fault tool | at least 80 % | 90 of 96 (94 %, range 87 to 97 %) | passed |
| Better than the engine of Phase 2, everything visible | more often right, and p below 0.05 | only the new one 16 times, only the old one 0 times, p = 0.000 | passed |
| Better than the engine of Phase 2 without router pings, even when that one skips the gap | the cause is named at least as often, and fewer wrong answers | only the new one 7 times, only the old one 0 times; wrong 0 against 7 | passed |
| Level 2 beats application data alone and port counters alone | more right than both | 30 against 18 and 12 | passed |
| Level 3 beats application data alone and port counters alone | more right than both | 30 against 18 and 12 | passed |
| Right when one part is named, level 1 | at least 90 % | 91 of 91 (100 %, range 96 to 100 %); coverage 91 of 92 (99 %, range 94 to 100 %) | passed |
| The answer holds the cause, alone or as one of two, level 1 | at least 90 % | 91 of 91 (100 %, range 96 to 100 %) | passed |
| Right when one part is named, level 2 | at least 90 % | 30 of 30 (100 %, range 89 to 100 %); coverage 30 of 92 (33 %, range 24 to 43 %) | passed |
| The answer holds the cause, alone or as one of two, level 2 | at least 90 % | 43 of 43 (100 %, range 92 to 100 %) | passed |
| Right when one part is named, level 3 | at least 90 % | 30 of 30 (100 %, range 89 to 100 %); coverage 30 of 92 (33 %, range 24 to 43 %) | passed |
| The answer holds the cause, alone or as one of two, level 3 | at least 90 % | 43 of 43 (100 %, range 92 to 100 %) | passed |
| Right when one part is named, level 4 | at least 90 % | 18 of 18 (100 %, range 82 to 100 %); coverage 18 of 92 (20 %, range 13 to 29 %) | passed |
| The answer holds the cause, alone or as one of two, level 4 | at least 90 % | 31 of 31 (100 %, range 89 to 100 %) | passed |
| False alarms in the control runs | at most 1 | 0 in 24 | passed |
| False alarms in the quiet time | at most 1 | 0 in 12.6 hours | passed |

## Everything visible (level 1)

|  | New engine | Engine of Phase 2 | Simple comparison |
|---|---|---|---|
| Faults noticed | 92 of 96 (96 %, range 90 to 98 %) | the same incidents | the same incidents |
| **Right, of all faults** | 91 of 96 (95 %, range 88 to 98 %) | 75 of 96 (78 %, range 69 to 85 %) | 83 of 96 (86 %, range 78 to 92 %) |
| The same without the links that only DNS uses | 77 of 80 (96 %, range 90 to 99 %) | 68 of 80 (85 %, range 76 to 91 %) | 78 of 80 (98 %, range 91 to 99 %) |
| Coverage: one part named, of the noticed faults | 91 of 92 (99 %, range 94 to 100 %) | 79 of 92 (86 %, range 77 to 92 %) | 92 of 92 (100 %, range 96 to 100 %) |
| Right when one part is named | 91 of 91 (100 %, range 96 to 100 %) | 75 of 79 (95 %, range 88 to 98 %) | 83 of 92 (90 %, range 82 to 95 %) |
| Two parts named, and one of them is the cause | 0 | 0 | 0 |
| Wrong part named | 0 | 4 | 9 |
| Right minus wrong | 91 | 71 | 74 |
| Wrong with a confidence of 0.8 or more | 0 | 0 | 3 |

On the same faults: only the new engine is right 16 times and only that of Phase 2 0 times (sign test: p = 0.000). Only the new engine is right 9 times and only the simple comparison 1 times (p = 0.021).

Detection took 5.4 s in the middle and 168.3 s at most. 3 runs had more than one incident; the first one is scored.

## Less data

The same 96 faults at every level; 4 were not noticed and count as not right everywhere. Where routers are silent, the numbers are the average of 10 draws. The new engine and the simple comparison get the evidence as PathLens delivers it. The engine of Phase 2 refuses when every ping is missing, so it also gets the evidence with the missing pings left out.

| Level | What the engine sees | New: right | New: one of two | New: wrong | New: no answer | New: right when one part is named | Phase 2 as delivered: right | Phase 2, gap left out: right | Phase 2, gap left out: wrong | Simple: right | Simple: one of two | Simple: wrong |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Everything | 91 of 96 (95 %, range 88 to 98 %) | 0 | 0 | 1 | 91 of 91 (100 %, range 96 to 100 %) | 75 | 75 | 4 | 83 | 0 | 9 |
| 2 | No router pings | 30 of 96 (31 %, range 23 to 41 %) | 13 | 0 | 49 | 30 of 30 (100 %, range 89 to 100 %) | 0 | 36 | 7 | 36 | 0 | 40 |
| 3 | No router pings, port counters every 30 s | 30 of 96 (31 %, range 23 to 41 %) | 13 | 0 | 49 | 30 of 30 (100 %, range 89 to 100 %) | 0 | 36 | 7 | 36 | 0 | 40 |
| 4 | Application and host data only | 18 of 96 (19 %, range 12 to 28 %) | 13 | 0 | 61 | 18 of 18 (100 %, range 82 to 100 %) | 0 | 24 | 7 | 24 | 0 | 52 |
| silent-75 | 75 % of the routers report | 75 of 96 (78 %, range 69 to 85 %) | 3.9 | 0 | 13.1 | 75 of 75 (100 %, range 95 to 100 %) | 65.1 | 65.1 | 5.1 | 70.9 | 0 | 17.1 |
| silent-50 | 50 % of the routers report | 61.2 of 96 (64 %, range 54 to 73 %) | 5.5 | 1.1 | 24.2 | 61.2 of 62.3 (98 %, range 91 to 100 %) | 55.1 | 55.1 | 6.2 | 59.2 | 0 | 26.8 |
| silent-25 | 25 % of the routers report | 44.2 of 96 (46 %, range 36 to 56 %) | 9.3 | 1.9 | 36.6 | 44.2 of 46.1 (96 %, range 86 to 99 %) | 42.4 | 43.1 | 8.1 | 46.1 | 0 | 35.8 |
| 1-clean | Side check: everything but the trace of our own fault tool | 90 of 96 (94 %, range 87 to 97 %) | 0 | 0 | 2 | 90 of 90 (100 %, range 96 to 100 %) |  | 74 | 4 | 82 | 0 | 10 |
| ports | Side check: port counters alone | 12 of 96 (12 %, range 7 to 21 %) | 0 | 0 | 80 | 12 of 12 (100 %, range 76 to 100 %) |  | 12 | 0 | 12 | 0 | 0 |
| ports-30 | Side check: port counters alone, every 30 s | 12 of 96 (12 %, range 7 to 21 %) | 0 | 0 | 80 | 12 of 12 (100 %, range 76 to 100 %) |  | 12 | 0 | 12 | 0 | 0 |

## By network

| network | Faults | new: right | new: one of two | new: wrong | new: no answer | new: not noticed | Phase 2: right | Phase 2: wrong | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|---|---|---|
| new-campus-1 | 8 | 8 | 0 | 0 | 0 | 0 | 7 | 0 | 7 | 1 |
| new-campus-2 | 8 | 8 | 0 | 0 | 0 | 0 | 6 | 1 | 7 | 1 |
| new-campus-3 | 8 | 7 | 0 | 0 | 0 | 1 | 6 | 0 | 7 | 0 |
| new-mesh-1 | 8 | 7 | 0 | 0 | 0 | 1 | 6 | 0 | 6 | 1 |
| new-mesh-2 | 8 | 8 | 0 | 0 | 0 | 0 | 7 | 0 | 7 | 1 |
| new-mesh-3 | 8 | 8 | 0 | 0 | 0 | 0 | 6 | 1 | 7 | 1 |
| new-ring-1 | 8 | 7 | 0 | 0 | 0 | 1 | 6 | 0 | 6 | 1 |
| new-ring-2 | 8 | 8 | 0 | 0 | 0 | 0 | 7 | 0 | 8 | 0 |
| new-ring-3 | 8 | 7 | 0 | 0 | 0 | 1 | 6 | 0 | 6 | 1 |
| new-tree-1 | 8 | 7 | 0 | 0 | 1 | 0 | 5 | 1 | 7 | 1 |
| new-tree-2 | 8 | 8 | 0 | 0 | 0 | 0 | 7 | 0 | 8 | 0 |
| new-tree-3 | 8 | 8 | 0 | 0 | 0 | 0 | 6 | 1 | 7 | 1 |

## By fault

| fault | Faults | new: right | new: one of two | new: wrong | new: no answer | new: not noticed | Phase 2: right | Phase 2: wrong | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|---|---|---|
| checkout-busy | 6 | 6 | 0 | 0 | 0 | 0 | 6 | 0 | 6 | 0 |
| database-busy | 6 | 6 | 0 | 0 | 0 | 0 | 6 | 0 | 6 | 0 |
| delay-strong | 12 | 12 | 0 | 0 | 0 | 0 | 8 | 4 | 8 | 4 |
| delay-weak | 12 | 12 | 0 | 0 | 0 | 0 | 0 | 0 | 10 | 2 |
| dns-slow | 6 | 6 | 0 | 0 | 0 | 0 | 6 | 0 | 6 | 0 |
| dns-stop | 6 | 6 | 0 | 0 | 0 | 0 | 6 | 0 | 6 | 0 |
| down | 12 | 12 | 0 | 0 | 0 | 0 | 12 | 0 | 10 | 2 |
| full | 12 | 12 | 0 | 0 | 0 | 0 | 12 | 0 | 12 | 0 |
| loss-strong | 12 | 12 | 0 | 0 | 0 | 0 | 12 | 0 | 11 | 1 |
| loss-weak | 12 | 7 | 0 | 0 | 1 | 4 | 7 | 0 | 8 | 0 |

## By place

| place | Faults | new: right | new: one of two | new: wrong | new: no answer | new: not noticed | Phase 2: right | Phase 2: wrong | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|---|---|---|
| host | 24 | 24 | 0 | 0 | 0 | 0 | 24 | 0 | 24 | 0 |
| link of the calls | 56 | 53 | 0 | 0 | 1 | 2 | 44 | 0 | 54 | 0 |
| link that only DNS uses | 16 | 14 | 0 | 0 | 0 | 2 | 7 | 4 | 5 | 9 |

## Runs that do not count

None.

## Every run

| Batch | Scenario | Broken part | Noticed after | New engine |  | Engine of Phase 2 |  | Simple comparison |  |
|---|---|---|---|---|---|---|---|---|---|
| new-campus-1-round-1 | loss-weak-l27 | L27 | 94.2 s | L27 (1) | right | L27 (1) | right | L27 (0.668) | right |
| new-campus-1-round-1 | full-l28 | L28 | 9.0 s | L28 (1) | right | L28 (1) | right | L28 (0.988) | right |
| new-campus-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-1-round-1 | down-l24 | L24 | 5.7 s | L24 (0.618) | right | L24 (0.618) | right | dns (0.911) | wrong |
| new-campus-1-round-1 | delay-strong-l25 | L25 | 5.4 s | L25 (1) | right | L25 (1) | right | L25 (0.993) | right |
| new-campus-1-round-1 | loss-strong-l21 | L21 | 55.3 s | L21 (1) | right | L21 (1) | right | L21 (1.0) | right |
| new-campus-1-round-1 | delay-weak-l26 | L26 | 5.2 s | L26 (1) | right | — | no answer | L26 (0.865) | right |
| new-campus-1-round-1 | dns-slow | dns | 5.1 s | dns (1) | right | dns (1) | right | dns (0.991) | right |
| new-campus-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-1-round-1 | database-busy | database | 3.6 s | database (1) | right | database (1) | right | database (0.939) | right |
| new-campus-2-round-1 | loss-strong-l30 | L30 | 19.3 s | L30 (1) | right | L30 (1) | right | L30 (0.865) | right |
| new-campus-2-round-1 | delay-weak-l27 | L27 | 14.2 s | L27 (1) | right | — | no answer | L27 (0.936) | right |
| new-campus-2-round-1 | down-l26 | L26 | 4.0 s | L26 (0.984) | right | L26 (0.984) | right | L26 (1.0) | right |
| new-campus-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-2-round-1 | delay-strong-l25 | L25 | 2.6 s | L25 (0.667) | right | dns (0.667) | wrong | dns (0.499) | wrong |
| new-campus-2-round-1 | loss-weak-l29 | L29 | 47.4 s | L29 (1) | right | L29 (1) | right | L29 (0.614) | right |
| new-campus-2-round-1 | checkout-busy | checkout | 2.3 s | checkout (1) | right | checkout (1) | right | checkout (0.943) | right |
| new-campus-2-round-1 | full-l21 | L21 | 11.2 s | L21 (1) | right | L21 (1) | right | L21 (0.976) | right |
| new-campus-2-round-1 | dns-slow | dns | 4.1 s | dns (1) | right | dns (1) | right | dns (0.991) | right |
| new-campus-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-3-round-1 | delay-strong-l23 | L23 | 4.7 s | L23 (1) | right | L23 (1) | right | L23 (0.994) | right |
| new-campus-3-round-1 | down-l22 | L22 | 4.5 s | L22 (1) | right | L22 (1) | right | L22 (1.0) | right |
| new-campus-3-round-1 | checkout-busy | checkout | 4.3 s | checkout (1) | right | checkout (1) | right | checkout (1.0) | right |
| new-campus-3-round-1 | dns-stop | dns | 3.2 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-campus-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-3-round-1 | loss-strong-l21 | L21 | 7.0 s | L21 (1) | right | L21 (1) | right | L21 (0.622) | right |
| new-campus-3-round-1 | delay-weak-l29 | L29 | 6.9 s | L29 (1) | right | — | no answer | L29 (0.861) | right |
| new-campus-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-campus-3-round-1 | full-l30 | L30 | 5.4 s | L30 (1) | right | L30 (1) | right | L30 (0.988) | right |
| new-campus-3-round-1 | loss-weak-l27 | L27 | — | — | not noticed | — | not noticed | — | not noticed |
| new-mesh-1-round-1 | checkout-busy | checkout | 2.6 s | checkout (1) | right | checkout (1) | right | checkout (0.935) | right |
| new-mesh-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-1-round-1 | full-l26 | L26 | 10.1 s | L26 (1) | right | L26 (1) | right | L26 (0.989) | right |
| new-mesh-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-1-round-1 | delay-strong-l29 | L29 | 1.9 s | L29 (1) | right | L29 (1) | right | L29 (0.986) | right |
| new-mesh-1-round-1 | delay-weak-l21 | L21 | 11.7 s | L21 (1) | right | — | no answer | L21 (0.875) | right |
| new-mesh-1-round-1 | dns-slow | dns | 1.6 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-mesh-1-round-1 | down-l32 | L32 | 6.4 s | L32 (0.615) | right | L32 (0.615) | right | dns (0.909) | wrong |
| new-mesh-1-round-1 | loss-weak-l24 | L24 | — | — | not noticed | — | not noticed | — | not noticed |
| new-mesh-1-round-1 | loss-strong-l25 | L25 | 20.9 s | L25 (1) | right | L25 (1) | right | L25 (0.644) | right |
| new-mesh-2-round-1 | delay-strong-l31 | L31 | 0.9 s | L31 (1) | right | L31 (1) | right | L31 (1.0) | right |
| new-mesh-2-round-1 | down-l21 | L21 | 5.9 s | L21 (1) | right | L21 (1) | right | L21 (1.0) | right |
| new-mesh-2-round-1 | loss-strong-l26 | L26 | 120.7 s | L26 (1) | right | L26 (1) | right | L26 (1.0) | right |
| new-mesh-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-2-round-1 | database-busy | database | 4.4 s | database (1) | right | database (1) | right | database (0.952) | right |
| new-mesh-2-round-1 | loss-weak-l30 | L30 | 43.8 s | L30 (1) | right | L30 (1) | right | L30 (0.46) | right |
| new-mesh-2-round-1 | dns-stop | dns | 3.8 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-mesh-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-2-round-1 | full-l32 | L32 | 7.6 s | L32 (1) | right | L32 (1) | right | L32 (0.977) | right |
| new-mesh-2-round-1 | delay-weak-l29 | L29 | 15.5 s | L29 (1) | right | — | no answer | dns (0.485) | wrong |
| new-mesh-3-round-1 | delay-weak-l23 | L23 | 4.2 s | L23 (1) | right | — | no answer | L23 (0.859) | right |
| new-mesh-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-3-round-1 | delay-strong-l21 | L21 | 2.9 s | L21 (0.667) | right | dns (0.667) | wrong | dns (0.499) | wrong |
| new-mesh-3-round-1 | full-l29 | L29 | 2.7 s | L29 (1) | right | L29 (1) | right | L29 (0.975) | right |
| new-mesh-3-round-1 | down-l22 | L22 | 5.5 s | L22 (0.992) | right | L22 (0.992) | right | L22 (1.0) | right |
| new-mesh-3-round-1 | loss-weak-l24 | L24 | 75.2 s | L24 (1) | right | L24 (1) | right | L24 (1.0) | right |
| new-mesh-3-round-1 | loss-strong-l28 | L28 | 25.0 s | L28 (1) | right | L28 (1) | right | L28 (0.662) | right |
| new-mesh-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-mesh-3-round-1 | database-busy | database | 3.4 s | database (1) | right | database (1) | right | database (0.922) | right |
| new-mesh-3-round-1 | dns-slow | dns | 2.6 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-ring-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-1-round-1 | delay-strong-l24 | L24 | 5.1 s | L24 (1) | right | L24 (1) | right | L24 (0.987) | right |
| new-ring-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-1-round-1 | full-l21 | L21 | 3.8 s | L21 (1) | right | L21 (1) | right | L21 (0.972) | right |
| new-ring-1-round-1 | loss-weak-l23 | L23 | — | — | not noticed | — | not noticed | — | not noticed |
| new-ring-1-round-1 | delay-weak-l27 | L27 | 6.6 s | L27 (1) | right | — | no answer | L27 (0.923) | right |
| new-ring-1-round-1 | down-l25 | L25 | 6.5 s | L25 (0.992) | right | L25 (0.992) | right | L25 (1.0) | right |
| new-ring-1-round-1 | dns-stop | dns | 6.3 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-ring-1-round-1 | checkout-busy | checkout | 1.2 s | checkout (1) | right | checkout (1) | right | checkout (0.953) | right |
| new-ring-1-round-1 | loss-strong-l26 | L26 | 50.1 s | L26 (0.79) | right | L26 (0.79) | right | dns (0.89) | wrong |
| new-ring-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-2-round-1 | loss-weak-l26 | L26 | 67.6 s | L26 (1) | right | L26 (1) | right | L26 (1.0) | right |
| new-ring-2-round-1 | loss-strong-l29 | L29 | 12.5 s | L29 (1) | right | L29 (1) | right | L29 (0.682) | right |
| new-ring-2-round-1 | delay-strong-l25 | L25 | 2.4 s | L25 (1) | right | L25 (1) | right | L25 (0.994) | right |
| new-ring-2-round-1 | delay-weak-l23 | L23 | 7.3 s | L23 (1) | right | — | no answer | L23 (0.922) | right |
| new-ring-2-round-1 | database-busy | database | 7.2 s | database (1) | right | database (1) | right | database (0.936) | right |
| new-ring-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-2-round-1 | full-l30 | L30 | 10.2 s | L30 (1) | right | L30 (1) | right | L30 (0.978) | right |
| new-ring-2-round-1 | down-l24 | L24 | 3.2 s | L24 (0.984) | right | L24 (0.984) | right | L24 (1.0) | right |
| new-ring-2-round-1 | dns-stop | dns | 2.9 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-ring-3-round-1 | dns-stop | dns | 4.1 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-ring-3-round-1 | full-l23 | L23 | 4.0 s | L23 (1) | right | L23 (1) | right | L23 (0.975) | right |
| new-ring-3-round-1 | database-busy | database | 1.9 s | database (1) | right | database (1) | right | database (0.937) | right |
| new-ring-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-3-round-1 | loss-strong-l30 | L30 | 55.0 s | L30 (1) | right | L30 (1) | right | L30 (0.785) | right |
| new-ring-3-round-1 | loss-weak-l28 | L28 | — | — | not noticed | — | not noticed | — | not noticed |
| new-ring-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-ring-3-round-1 | down-l22 | L22 | 3.8 s | L22 (0.984) | right | L22 (0.984) | right | L22 (1.0) | right |
| new-ring-3-round-1 | delay-weak-l21 | L21 | 13.5 s | L21 (1) | right | — | no answer | dns (0.501) | wrong |
| new-ring-3-round-1 | delay-strong-l24 | L24 | 3.4 s | L24 (1) | right | L24 (1) | right | L24 (0.988) | right |
| new-tree-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-1-round-1 | delay-weak-l27 | L27 | 8.7 s | L27 (1) | right | — | no answer | L27 (0.932) | right |
| new-tree-1-round-1 | dns-slow | dns | 3.6 s | dns (1) | right | dns (1) | right | dns (0.99) | right |
| new-tree-1-round-1 | delay-strong-l22 | L22 | 3.4 s | L22 (0.667) | right | dns (0.667) | wrong | dns (0.502) | wrong |
| new-tree-1-round-1 | loss-weak-l21 | L21 | 168.3 s | — | no answer | — | no answer | L21 (0.557) | right |
| new-tree-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-1-round-1 | down-l25 | L25 | 2.1 s | L25 (0.992) | right | L25 (0.992) | right | L25 (1.0) | right |
| new-tree-1-round-1 | loss-strong-l23 | L23 | 16.9 s | L23 (1) | right | L23 (1) | right | L23 (0.848) | right |
| new-tree-1-round-1 | full-l26 | L26 | 6.8 s | L26 (1) | right | L26 (1) | right | L26 (0.976) | right |
| new-tree-1-round-1 | database-busy | database | 9.7 s | database (1) | right | database (1) | right | database (0.936) | right |
| new-tree-2-round-1 | down-l26 | L26 | 2.7 s | L26 (0.992) | right | L26 (0.992) | right | L26 (1.0) | right |
| new-tree-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-2-round-1 | delay-weak-l24 | L24 | 15.0 s | L24 (1) | right | — | no answer | L24 (0.873) | right |
| new-tree-2-round-1 | loss-weak-l27 | L27 | 14.9 s | L27 (1) | right | L27 (1) | right | L27 (0.616) | right |
| new-tree-2-round-1 | checkout-busy | checkout | 4.8 s | checkout (1) | right | checkout (1) | right | checkout (0.944) | right |
| new-tree-2-round-1 | delay-strong-l21 | L21 | 3.7 s | L21 (1) | right | L21 (1) | right | L21 (0.994) | right |
| new-tree-2-round-1 | dns-stop | dns | 3.6 s | dns (1) | right | dns (1) | right | dns (1.0) | right |
| new-tree-2-round-1 | loss-strong-l23 | L23 | 13.4 s | L23 (1) | right | L23 (1) | right | L23 (1.0) | right |
| new-tree-2-round-1 | full-l25 | L25 | 8.3 s | L25 (1) | right | L25 (1) | right | L25 (0.975) | right |
| new-tree-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be | — | quiet, as it should be |
| new-tree-3-round-1 | delay-weak-l25 | L25 | 14.1 s | L25 (1) | right | — | no answer | L25 (0.876) | right |
| new-tree-3-round-1 | dns-slow | dns | 3.9 s | dns (1) | right | dns (1) | right | dns (0.992) | right |
| new-tree-3-round-1 | full-l23 | L23 | 3.5 s | L23 (1) | right | L23 (1) | right | L23 (0.975) | right |
| new-tree-3-round-1 | checkout-busy | checkout | 1.4 s | checkout (1) | right | checkout (1) | right | checkout (0.932) | right |
| new-tree-3-round-1 | loss-weak-l26 | L26 | 5.4 s | L26 (1) | right | L26 (1) | right | L26 (0.553) | right |
| new-tree-3-round-1 | loss-strong-l24 | L24 | 5.2 s | L24 (1) | right | L24 (1) | right | L24 (0.67) | right |
| new-tree-3-round-1 | delay-strong-l22 | L22 | 5.1 s | L22 (0.667) | right | dns (0.667) | wrong | dns (0.499) | wrong |
| new-tree-3-round-1 | down-l21 | L21 | 5.0 s | L21 (1) | right | L21 (1) | right | L21 (1.0) | right |
