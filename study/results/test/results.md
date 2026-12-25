# Results: test

Written by `study/score.py`: 12 networks, 96 faults, 24 control runs. Ranges are 95 %, the wider one of two calculations: over the runs and over the networks.

## Pass marks

| Measure | Pass mark | Result |  |
|---|---|---|---|
| Right first suspect, everything visible | at least 80 % | 77 of 96 (80 %, range 71 to 87 %) | passed |
| The same without the trace of our own fault tool | at least 80 % | 77 of 96 (80 %, range 71 to 87 %) | passed |
| Level 2 beats application data alone and port counters alone | more right than both | 36 against 24 and 12 | passed |
| Level 3 beats application data alone and port counters alone | more right than both | 36 against 24 and 12 | passed |
| Right when one part is named, level 1 | at least 90 % | 77 of 82 (94 %, range 87 to 97 %); coverage 82 of 95 (86 %, range 78 to 92 %) | passed |
| Right when one part is named, level 2 | at least 90 % | 36 of 46 (78 %, range 64 to 88 %); coverage 46 of 95 (48 %, range 39 to 58 %) | **not passed** |
| Right when one part is named, level 3 | at least 90 % | 36 of 46 (78 %, range 64 to 88 %); coverage 46 of 95 (48 %, range 39 to 58 %) | **not passed** |
| Right when one part is named, level 4 | at least 90 % | 24 of 34 (71 %, range 54 to 83 %); coverage 34 of 95 (36 %, range 27 to 46 %) | **not passed** |
| False alarms in the control runs | at most 1 | 0 in 24 | passed |
| False alarms in the quiet time | at most 1 | 0 in 12.6 hours | passed |

## Everything visible (level 1)

|  | Rules of Phase 2 | Simple comparison |
|---|---|---|
| Faults noticed | 95 of 96 (99 %, range 94 to 100 %) | the same incidents |
| **Right first suspect, of all faults** | 77 of 96 (80 %, range 71 to 87 %) | 84 of 96 (88 %, range 80 to 95 %) |
| The same without the links that only DNS uses | 68 of 81 (84 %, range 74 to 90 %) | 77 of 81 (95 %, range 89 to 100 %) |
| Coverage: one part named, of the noticed faults | 82 of 95 (86 %, range 78 to 92 %) | 94 of 95 (99 %, range 94 to 100 %) |
| Right when one part is named | 77 of 82 (94 %, range 87 to 97 %) | 84 of 94 (89 %, range 82 to 94 %) |
| Wrong part named | 5 | 10 |
| Right minus wrong | 72 | 74 |
| Wrong with a confidence of 0.8 or more | 0 | 4 |

On the same faults: only the rules are right 7 times, only the simple comparison 14 times (sign test: p = 0.19).

Detection took 5.5 s in the middle and 164.7 s at most. 4 runs had more than one incident; the first one is scored.

## Less data

The same 96 faults at every level; 1 were not noticed and count as not right everywhere. Where routers are silent, the numbers are the average of 10 draws.

| Level | What the engine sees | Form | Rules: right | Rules: right when named | Rules: wrong | Rules: no answer | Simple: right | Simple: wrong |
|---|---|---|---|---|---|---|---|---|
| 1 | Everything |  | 77 of 96 (80 %, range 71 to 87 %) | 77 of 82 (94 %, range 87 to 97 %) | 5 | 13 | 84 of 96 (88 %, range 80 to 95 %) | 10 |
| 2 | No router pings | as delivered | 0 of 96 (0 %, range 0 to 4 %) | none | 0 | 95 | 36 of 96 (38 %, range 28 to 47 %) | 36 |
| 2 | No router pings | hidden pings left out | 36 of 96 (38 %, range 28 to 47 %) | 36 of 46 (78 %, range 64 to 88 %) | 10 | 49 | 36 of 96 (38 %, range 28 to 47 %) | 36 |
| 3 | No router pings, port counters every 30 s | as delivered | 0 of 96 (0 %, range 0 to 4 %) | none | 0 | 95 | 36 of 96 (38 %, range 28 to 47 %) | 36 |
| 3 | No router pings, port counters every 30 s | hidden pings left out | 36 of 96 (38 %, range 28 to 47 %) | 36 of 46 (78 %, range 64 to 88 %) | 10 | 49 | 36 of 96 (38 %, range 28 to 47 %) | 36 |
| 4 | Application and host data only | as delivered | 0 of 96 (0 %, range 0 to 4 %) | none | 0 | 95 | 24 of 96 (25 %, range 17 to 35 %) | 45 |
| 4 | Application and host data only | hidden pings left out | 24 of 96 (25 %, range 17 to 35 %) | 24 of 34 (71 %, range 54 to 83 %) | 10 | 61 | 24 of 96 (25 %, range 17 to 35 %) | 45 |
| silent-75 | 75 % of the routers report | as delivered | 67.5 of 96 (70 %, range 61 to 79 %) | 67.5 of 73.7 (92 %, range 83 to 96 %) | 6.2 | 21.3 | 73.6 of 96 (77 %, range 67 to 84 %) | 15.8 |
| silent-75 | 75 % of the routers report | hidden pings left out | 67.5 of 96 (70 %, range 61 to 79 %) | 67.5 of 73.7 (92 %, range 83 to 96 %) | 6.2 | 21.3 | 73.6 of 96 (77 %, range 67 to 84 %) | 15.8 |
| silent-50 | 50 % of the routers report | as delivered | 58 of 96 (60 %, range 50 to 70 %) | 58 of 65.1 (89 %, range 79 to 95 %) | 7.1 | 29.9 | 63 of 96 (66 %, range 56 to 74 %) | 21.5 |
| silent-50 | 50 % of the routers report | hidden pings left out | 58 of 96 (60 %, range 50 to 70 %) | 58 of 65.1 (89 %, range 79 to 95 %) | 7.1 | 29.9 | 63 of 96 (66 %, range 56 to 74 %) | 21.5 |
| silent-25 | 25 % of the routers report | as delivered | 42.2 of 96 (44 %, range 34 to 54 %) | 42.2 of 50.6 (83 %, range 71 to 91 %) | 8.4 | 44.4 | 46.5 of 96 (48 %, range 39 to 58 %) | 31.1 |
| silent-25 | 25 % of the routers report | hidden pings left out | 43 of 96 (45 %, range 35 to 55 %) | 43 of 51.8 (83 %, range 71 to 91 %) | 8.8 | 43.2 | 46.5 of 96 (48 %, range 39 to 58 %) | 31.1 |
| 1-clean | Side check: everything but the trace of our own fault tool | hidden pings left out | 77 of 96 (80 %, range 71 to 87 %) | 77 of 82 (94 %, range 87 to 97 %) | 5 | 13 | 84 of 96 (88 %, range 80 to 95 %) | 10 |
| ports | Side check: port counters alone | hidden pings left out | 12 of 96 (12 %, range 7 to 21 %) | 12 of 12 (100 %, range 76 to 100 %) | 0 | 83 | 12 of 96 (12 %, range 7 to 21 %) | 0 |
| ports-30 | Side check: port counters alone, every 30 s | hidden pings left out | 12 of 96 (12 %, range 7 to 21 %) | 12 of 12 (100 %, range 76 to 100 %) | 0 | 83 | 12 of 96 (12 %, range 7 to 21 %) | 0 |

## By network

| network | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| test-campus-1 | 8 | 7 | 0 | 1 | 0 | 7 | 1 |
| test-campus-2 | 8 | 6 | 0 | 2 | 0 | 6 | 1 |
| test-campus-3 | 8 | 6 | 1 | 1 | 0 | 8 | 0 |
| test-mesh-1 | 8 | 6 | 1 | 1 | 0 | 7 | 1 |
| test-mesh-2 | 8 | 7 | 0 | 1 | 0 | 8 | 0 |
| test-mesh-3 | 8 | 6 | 1 | 1 | 0 | 7 | 1 |
| test-ring-1 | 8 | 6 | 1 | 1 | 0 | 7 | 1 |
| test-ring-2 | 8 | 7 | 0 | 1 | 0 | 7 | 1 |
| test-ring-3 | 8 | 7 | 0 | 1 | 0 | 6 | 2 |
| test-tree-1 | 8 | 6 | 1 | 1 | 0 | 8 | 0 |
| test-tree-2 | 8 | 6 | 0 | 1 | 1 | 5 | 2 |
| test-tree-3 | 8 | 7 | 0 | 1 | 0 | 8 | 0 |

## By fault

| fault | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| checkout-busy | 6 | 6 | 0 | 0 | 0 | 6 | 0 |
| database-busy | 6 | 6 | 0 | 0 | 0 | 6 | 0 |
| delay-strong | 12 | 7 | 5 | 0 | 0 | 9 | 3 |
| delay-weak | 12 | 0 | 0 | 12 | 0 | 12 | 0 |
| dns-slow | 6 | 6 | 0 | 0 | 0 | 4 | 2 |
| dns-stop | 6 | 6 | 0 | 0 | 0 | 6 | 0 |
| down | 12 | 12 | 0 | 0 | 0 | 9 | 3 |
| full | 12 | 12 | 0 | 0 | 0 | 12 | 0 |
| loss-strong | 12 | 12 | 0 | 0 | 0 | 10 | 2 |
| loss-weak | 12 | 10 | 0 | 1 | 1 | 10 | 0 |

## By place

| place | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| host | 24 | 24 | 0 | 0 | 0 | 22 | 2 |
| link of the calls | 57 | 44 | 0 | 12 | 1 | 55 | 0 |
| link that only DNS uses | 15 | 9 | 5 | 1 | 0 | 7 | 8 |

## Runs that do not count

None.

## Every run

| Batch | Scenario | Broken part | Noticed after | Rules |  | Simple comparison |  |
|---|---|---|---|---|---|---|---|
| test-campus-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-1-round-1 | full-l22 | L22 | 6.6 s | L22 (1) | right | L22 (0.988) | right |
| test-campus-1-round-1 | dns-stop | dns | 4.5 s | dns (1) | right | dns (1.0) | right |
| test-campus-1-round-1 | checkout-busy | checkout | 4.3 s | checkout (1) | right | checkout (0.945) | right |
| test-campus-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-1-round-1 | delay-strong-l28 | L28 | 2.2 s | L28 (1) | right | L28 (0.987) | right |
| test-campus-1-round-1 | loss-strong-l21 | L21 | 12.0 s | L21 (1) | right | L21 (0.819) | right |
| test-campus-1-round-1 | loss-weak-l24 | L24 | 16.9 s | L24 (1) | right | L24 (0.738) | right |
| test-campus-1-round-1 | down-l23 | L23 | 1.8 s | L23 (0.63) | right | dns (0.91) | wrong |
| test-campus-1-round-1 | delay-weak-l25 | L25 | 11.6 s | — | no answer | L25 (0.928) | right |
| test-campus-2-round-1 | delay-weak-l29 | L29 | 6.2 s | — | no answer | L29 (0.863) | right |
| test-campus-2-round-1 | checkout-busy | checkout | 1.0 s | checkout (1) | right | checkout (0.936) | right |
| test-campus-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-2-round-1 | dns-slow | dns | 3.9 s | dns (0.667) | right | dns (0.499) | right |
| test-campus-2-round-1 | full-l22 | L22 | 3.7 s | L22 (1) | right | L22 (1.0) | right |
| test-campus-2-round-1 | down-l23 | L23 | 1.6 s | L23 (1) | right | L23 (1.0) | right |
| test-campus-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-2-round-1 | loss-strong-l21 | L21 | 10.0 s | L21 (0.97) | right | dns (0.721) | wrong |
| test-campus-2-round-1 | delay-strong-l25 | L25 | 4.9 s | L25 (1) | right | L25 (0.994) | right |
| test-campus-2-round-1 | loss-weak-l24 | L24 | 164.7 s | — | no answer | — | no answer |
| test-campus-3-round-1 | delay-weak-l30 | L30 | 10.5 s | — | no answer | L30 (0.928) | right |
| test-campus-3-round-1 | database-busy | database | 5.3 s | database (1) | right | database (0.928) | right |
| test-campus-3-round-1 | dns-stop | dns | 4.3 s | dns (1) | right | dns (1.0) | right |
| test-campus-3-round-1 | loss-strong-l32 | L32 | 24.2 s | L32 (1) | right | L32 (1.0) | right |
| test-campus-3-round-1 | full-l31 | L31 | 4.0 s | L31 (1) | right | L31 (0.976) | right |
| test-campus-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-3-round-1 | delay-strong-l27 | L27 | 0.8 s | dns (0.667) | wrong | L27 (0.504) | right |
| test-campus-3-round-1 | loss-weak-l29 | L29 | 70.6 s | L29 (1) | right | L29 (0.698) | right |
| test-campus-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-campus-3-round-1 | down-l22 | L22 | 4.2 s | L22 (0.984) | right | L22 (1.0) | right |
| test-mesh-1-round-1 | database-busy | database | 6.4 s | database (1) | right | database (0.942) | right |
| test-mesh-1-round-1 | loss-strong-l29 | L29 | 70.7 s | L29 (1) | right | L29 (0.879) | right |
| test-mesh-1-round-1 | delay-weak-l23 | L23 | 10.6 s | — | no answer | L23 (1.0) | right |
| test-mesh-1-round-1 | down-l27 | L27 | 5.5 s | L27 (0.968) | right | L27 (1.0) | right |
| test-mesh-1-round-1 | delay-strong-l28 | L28 | 5.3 s | dns (0.667) | wrong | dns (0.5) | wrong |
| test-mesh-1-round-1 | full-l22 | L22 | 10.2 s | L22 (1) | right | L22 (1.0) | right |
| test-mesh-1-round-1 | dns-slow | dns | 3.1 s | dns (0.667) | right | dns (0.499) | right |
| test-mesh-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-1-round-1 | loss-weak-l30 | L30 | 6.8 s | L30 (1) | right | L30 (1.0) | right |
| test-mesh-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-2-round-1 | checkout-busy | checkout | 6.6 s | checkout (1) | right | checkout (1.0) | right |
| test-mesh-2-round-1 | delay-weak-l24 | L24 | 10.6 s | — | no answer | L24 (0.868) | right |
| test-mesh-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-2-round-1 | delay-strong-l26 | L26 | 4.3 s | L26 (1) | right | L26 (0.986) | right |
| test-mesh-2-round-1 | full-l29 | L29 | 4.2 s | L29 (1) | right | L29 (0.987) | right |
| test-mesh-2-round-1 | down-l22 | L22 | 2.1 s | L22 (1) | right | L22 (1.0) | right |
| test-mesh-2-round-1 | dns-slow | dns | 1.9 s | dns (0.667) | right | dns (0.499) | right |
| test-mesh-2-round-1 | loss-weak-l31 | L31 | 11.8 s | L31 (1) | right | L31 (1.0) | right |
| test-mesh-2-round-1 | loss-strong-l23 | L23 | 6.7 s | L23 (1) | right | L23 (1.0) | right |
| test-mesh-3-round-1 | delay-weak-l21 | L21 | 12.5 s | — | no answer | L21 (0.935) | right |
| test-mesh-3-round-1 | down-l27 | L27 | 2.3 s | L27 (0.984) | right | L27 (1.0) | right |
| test-mesh-3-round-1 | loss-weak-l28 | L28 | 22.1 s | L28 (1) | right | L28 (0.554) | right |
| test-mesh-3-round-1 | loss-strong-l32 | L32 | 76.9 s | L32 (1) | right | L32 (1.0) | right |
| test-mesh-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-3-round-1 | dns-stop | dns | 5.5 s | dns (1) | right | dns (1.0) | right |
| test-mesh-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-mesh-3-round-1 | checkout-busy | checkout | 4.3 s | checkout (1) | right | checkout (0.942) | right |
| test-mesh-3-round-1 | full-l22 | L22 | 8.2 s | L22 (1) | right | L22 (1.0) | right |
| test-mesh-3-round-1 | delay-strong-l29 | L29 | 1.1 s | dns (0.667) | wrong | dns (0.499) | wrong |
| test-ring-1-round-1 | dns-slow | dns | 0.9 s | dns (0.667) | right | dns (0.499) | right |
| test-ring-1-round-1 | delay-strong-l26 | L26 | 0.8 s | dns (0.667) | wrong | dns (0.499) | wrong |
| test-ring-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-ring-1-round-1 | delay-weak-l25 | L25 | 14.6 s | — | no answer | L25 (0.869) | right |
| test-ring-1-round-1 | down-l23 | L23 | 4.5 s | L23 (0.968) | right | L23 (1.0) | right |
| test-ring-1-round-1 | loss-weak-l24 | L24 | 34.2 s | L24 (1) | right | L24 (1.0) | right |
| test-ring-1-round-1 | loss-strong-l21 | L21 | 9.1 s | L21 (1) | right | L21 (1.0) | right |
| test-ring-1-round-1 | database-busy | database | 4.0 s | database (1) | right | database (0.936) | right |
| test-ring-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-ring-1-round-1 | full-l27 | L27 | 6.9 s | L27 (1) | right | L27 (0.976) | right |
| test-ring-2-round-1 | checkout-busy | checkout | 5.5 s | checkout (1) | right | checkout (0.941) | right |
| test-ring-2-round-1 | full-l21 | L21 | 4.4 s | L21 (1) | right | L21 (0.974) | right |
| test-ring-2-round-1 | loss-weak-l22 | L22 | 57.3 s | L22 (1) | right | L22 (0.629) | right |
| test-ring-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-ring-2-round-1 | delay-strong-l28 | L28 | 5.9 s | L28 (1) | right | L28 (0.988) | right |
| test-ring-2-round-1 | delay-weak-l24 | L24 | 15.8 s | — | no answer | L24 (1.0) | right |
| test-ring-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-ring-2-round-1 | dns-stop | dns | 4.6 s | dns (1) | right | dns (1.0) | right |
| test-ring-2-round-1 | loss-strong-l25 | L25 | 14.4 s | L25 (1) | right | L25 (0.865) | right |
| test-ring-2-round-1 | down-l27 | L27 | 4.3 s | L27 (0.62) | right | dns (0.911) | wrong |
| test-ring-3-round-1 | full-l22 | L22 | 8.7 s | L22 (1) | right | L22 (0.977) | right |
| test-ring-3-round-1 | dns-slow | dns | 1.6 s | dns (0.667) | right | L27 (0.503) | wrong |
| test-ring-3-round-1 | database-busy | database | 6.4 s | database (1) | right | database (0.941) | right |
| test-ring-3-round-1 | loss-strong-l25 | L25 | 20.7 s | L25 (1) | right | L25 (0.855) | right |
| test-ring-3-round-1 | down-l27 | L27 | 5.6 s | L27 (0.621) | right | dns (0.91) | wrong |
| test-ring-3-round-1 | delay-strong-l21 | L21 | 5.3 s | L21 (1) | right | L21 (1.0) | right |
| test-ring-3-round-1 | loss-weak-l29 | L29 | 30.2 s | L29 (1) | right | L29 (1.0) | right |
| test-ring-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-ring-3-round-1 | delay-weak-l28 | L28 | 3.8 s | — | no answer | L28 (0.927) | right |
| test-ring-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-1-round-1 | delay-strong-l22 | L22 | 1.7 s | dns (0.667) | wrong | L22 (0.502) | right |
| test-tree-1-round-1 | dns-stop | dns | 1.6 s | dns (1) | right | dns (1.0) | right |
| test-tree-1-round-1 | loss-strong-l23 | L23 | 21.4 s | L23 (1) | right | L23 (0.717) | right |
| test-tree-1-round-1 | full-l25 | L25 | 6.3 s | L25 (1) | right | L25 (0.976) | right |
| test-tree-1-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-1-round-1 | down-l26 | L26 | 2.9 s | L26 (1) | right | L26 (1.0) | right |
| test-tree-1-round-1 | delay-weak-l21 | L21 | 2.6 s | — | no answer | L21 (0.917) | right |
| test-tree-1-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-1-round-1 | database-busy | database | 1.4 s | database (1) | right | database (0.928) | right |
| test-tree-1-round-1 | loss-weak-l24 | L24 | 100.7 s | L24 (1) | right | L24 (1.0) | right |
| test-tree-2-round-1 | dns-slow | dns | 1.8 s | dns (0.667) | right | L24 (0.503) | wrong |
| test-tree-2-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-2-round-1 | down-l27 | L27 | 5.7 s | L27 (1) | right | L27 (1.0) | right |
| test-tree-2-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-2-round-1 | delay-weak-l25 | L25 | 14.3 s | — | no answer | L25 (0.935) | right |
| test-tree-2-round-1 | loss-strong-l24 | L24 | 39.2 s | L24 (0.655) | right | dns (0.94) | wrong |
| test-tree-2-round-1 | loss-weak-l26 | L26 | — | — | not noticed | — | not noticed |
| test-tree-2-round-1 | delay-strong-l21 | L21 | 4.0 s | L21 (1) | right | L21 (0.994) | right |
| test-tree-2-round-1 | checkout-busy | checkout | 3.9 s | checkout (1) | right | checkout (0.962) | right |
| test-tree-2-round-1 | full-l28 | L28 | 2.9 s | L28 (1) | right | L28 (0.973) | right |
| test-tree-3-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-3-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| test-tree-3-round-1 | down-l28 | L28 | 4.4 s | L28 (0.984) | right | L28 (1.0) | right |
| test-tree-3-round-1 | delay-strong-l26 | L26 | 4.1 s | L26 (1) | right | L26 (0.994) | right |
| test-tree-3-round-1 | database-busy | database | 3.9 s | database (1) | right | database (0.919) | right |
| test-tree-3-round-1 | delay-weak-l23 | L23 | 7.9 s | — | no answer | L23 (0.919) | right |
| test-tree-3-round-1 | full-l22 | L22 | 7.8 s | L22 (1) | right | L22 (0.974) | right |
| test-tree-3-round-1 | dns-stop | dns | 5.6 s | dns (1) | right | dns (1.0) | right |
| test-tree-3-round-1 | loss-strong-l21 | L21 | 150.4 s | L21 (1) | right | L21 (1.0) | right |
| test-tree-3-round-1 | loss-weak-l24 | L24 | 35.3 s | L24 (1) | right | L24 (0.66) | right |
