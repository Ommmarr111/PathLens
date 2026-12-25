# Results: tuning

Written by `study/score.py`: 4 networks, 32 faults, 8 control runs. Ranges are 95 %, the wider one of two calculations: over the runs and over the networks.

## Pass marks

| Measure | Pass mark | Result |  |
|---|---|---|---|
| Right first suspect, everything visible | at least 80 % | 28 of 32 (88 %, range 72 to 95 %) | passed |
| The same without the trace of our own fault tool | at least 80 % | 27 of 32 (84 %, range 68 to 93 %) | passed |
| Level 2 beats application data alone and port counters alone | more right than both | 12 against 8 and 4 | passed |
| Level 3 beats application data alone and port counters alone | more right than both | 12 against 8 and 4 | passed |
| Right when one part is named, level 1 | at least 90 % | 28 of 28 (100 %, range 88 to 100 %); coverage 28 of 32 (88 %, range 72 to 95 %) | passed |
| Right when one part is named, level 2 | at least 90 % | 12 of 14 (86 %, range 63 to 100 %); coverage 14 of 32 (44 %, range 28 to 61 %) | **not passed** |
| Right when one part is named, level 3 | at least 90 % | 12 of 14 (86 %, range 63 to 100 %); coverage 14 of 32 (44 %, range 28 to 61 %) | **not passed** |
| Right when one part is named, level 4 | at least 90 % | 8 of 10 (80 %, range 50 to 100 %); coverage 10 of 32 (31 %, range 18 to 49 %) | **not passed** |
| False alarms in the control runs | at most 1 | 0 in 8 | passed |
| False alarms in the quiet time | at most 1 | 0 in 4.2 hours | passed |

## Everything visible (level 1)

|  | Rules of Phase 2 | Simple comparison |
|---|---|---|
| Faults noticed | 32 of 32 (100 %, range 89 to 100 %) | the same incidents |
| **Right first suspect, of all faults** | 28 of 32 (88 %, range 72 to 95 %) | 28 of 32 (88 %, range 71 to 100 %) |
| The same without the links that only DNS uses | 25 of 28 (89 %, range 73 to 96 %) | 27 of 28 (96 %, range 85 to 100 %) |
| Coverage: one part named, of the noticed faults | 28 of 32 (88 %, range 72 to 95 %) | 32 of 32 (100 %, range 89 to 100 %) |
| Right when one part is named | 28 of 28 (100 %, range 88 to 100 %) | 28 of 32 (88 %, range 71 to 100 %) |
| Wrong part named | 0 | 4 |
| Right minus wrong | 28 | 24 |
| Wrong with a confidence of 0.8 or more | 0 | 2 |

On the same faults: only the rules are right 3 times, only the simple comparison 3 times (sign test: p = 1.00).

Detection took 6.0 s in the middle and 93.8 s at most. 2 runs had more than one incident; the first one is scored.

## Less data

The same 32 faults at every level; 0 were not noticed and count as not right everywhere. Where routers are silent, the numbers are the average of 10 draws.

| Level | What the engine sees | Form | Rules: right | Rules: right when named | Rules: wrong | Rules: no answer | Simple: right | Simple: wrong |
|---|---|---|---|---|---|---|---|---|
| 1 | Everything |  | 28 of 32 (88 %, range 72 to 95 %) | 28 of 28 (100 %, range 88 to 100 %) | 0 | 4 | 28 of 32 (88 %, range 71 to 100 %) | 4 |
| 2 | No router pings | as delivered | 0 of 32 (0 %, range 0 to 11 %) | none | 0 | 32 | 12 of 32 (38 %, range 23 to 55 %) | 10 |
| 2 | No router pings | hidden pings left out | 12 of 32 (38 %, range 23 to 55 %) | 12 of 14 (86 %, range 63 to 100 %) | 2 | 18 | 12 of 32 (38 %, range 23 to 55 %) | 10 |
| 3 | No router pings, port counters every 30 s | as delivered | 0 of 32 (0 %, range 0 to 11 %) | none | 0 | 32 | 12 of 32 (38 %, range 23 to 55 %) | 10 |
| 3 | No router pings, port counters every 30 s | hidden pings left out | 12 of 32 (38 %, range 23 to 55 %) | 12 of 14 (86 %, range 63 to 100 %) | 2 | 18 | 12 of 32 (38 %, range 23 to 55 %) | 10 |
| 4 | Application and host data only | as delivered | 0 of 32 (0 %, range 0 to 11 %) | none | 0 | 32 | 8 of 32 (25 %, range 13 to 42 %) | 11 |
| 4 | Application and host data only | hidden pings left out | 8 of 32 (25 %, range 13 to 42 %) | 8 of 10 (80 %, range 50 to 100 %) | 2 | 22 | 8 of 32 (25 %, range 13 to 42 %) | 11 |
| silent-75 | 75 % of the routers report | as delivered | 24.3 of 32 (76 %, range 61 to 91 %) | 24.3 of 25.2 (96 %, range 81 to 99 %) | 0.9 | 6.8 | 25.4 of 32 (79 %, range 57 to 100 %) | 4.3 |
| silent-75 | 75 % of the routers report | hidden pings left out | 24.3 of 32 (76 %, range 61 to 91 %) | 24.3 of 25.2 (96 %, range 81 to 99 %) | 0.9 | 6.8 | 25.4 of 32 (79 %, range 57 to 100 %) | 4.3 |
| silent-50 | 50 % of the routers report | as delivered | 21 of 32 (66 %, range 48 to 80 %) | 21 of 22 (95 %, range 78 to 99 %) | 1 | 10 | 21.9 of 32 (68 %, range 51 to 82 %) | 5.8 |
| silent-50 | 50 % of the routers report | hidden pings left out | 21 of 32 (66 %, range 48 to 80 %) | 21 of 22 (95 %, range 78 to 99 %) | 1 | 10 | 21.9 of 32 (68 %, range 51 to 82 %) | 5.8 |
| silent-25 | 25 % of the routers report | as delivered | 14.7 of 32 (46 %, range 30 to 63 %) | 14.7 of 15.9 (92 %, range 70 to 98 %) | 1.2 | 16.1 | 15.1 of 32 (47 %, range 31 to 64 %) | 7.9 |
| silent-25 | 25 % of the routers report | hidden pings left out | 14.7 of 32 (46 %, range 30 to 63 %) | 14.7 of 15.9 (92 %, range 70 to 98 %) | 1.2 | 16.1 | 15.1 of 32 (47 %, range 31 to 64 %) | 7.9 |
| 1-clean | Side check: everything but the trace of our own fault tool | hidden pings left out | 27 of 32 (84 %, range 68 to 93 %) | 27 of 27 (100 %, range 88 to 100 %) | 0 | 5 | 27 of 32 (84 %, range 59 to 100 %) | 4 |
| ports | Side check: port counters alone | hidden pings left out | 4 of 32 (12 %, range 5 to 28 %) | 4 of 4 (100 %, range 51 to 100 %) | 0 | 28 | 4 of 32 (12 %, range 5 to 28 %) | 0 |
| ports-30 | Side check: port counters alone, every 30 s | hidden pings left out | 4 of 32 (12 %, range 5 to 28 %) | 4 of 4 (100 %, range 51 to 100 %) | 0 | 28 | 4 of 32 (12 %, range 5 to 28 %) | 0 |

## By network

| network | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| pilot | 8 | 7 | 0 | 1 | 0 | 8 | 0 |
| tuning-campus | 8 | 7 | 0 | 1 | 0 | 7 | 1 |
| tuning-ring | 8 | 7 | 0 | 1 | 0 | 7 | 1 |
| v6 | 8 | 7 | 0 | 1 | 0 | 6 | 2 |

## By fault

| fault | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| checkout-busy | 2 | 2 | 0 | 0 | 0 | 2 | 0 |
| database-busy | 2 | 2 | 0 | 0 | 0 | 2 | 0 |
| delay-strong | 4 | 4 | 0 | 0 | 0 | 4 | 0 |
| delay-weak | 4 | 0 | 0 | 4 | 0 | 3 | 1 |
| dns-slow | 2 | 2 | 0 | 0 | 0 | 1 | 1 |
| dns-stop | 2 | 2 | 0 | 0 | 0 | 2 | 0 |
| down | 4 | 4 | 0 | 0 | 0 | 3 | 1 |
| full | 4 | 4 | 0 | 0 | 0 | 4 | 0 |
| loss-strong | 4 | 4 | 0 | 0 | 0 | 4 | 0 |
| loss-weak | 4 | 4 | 0 | 0 | 0 | 3 | 1 |

## By place

| place | Faults | rules: right | rules: wrong | rules: no answer | rules: not noticed | simple: right | simple: wrong |
|---|---|---|---|---|---|---|---|
| host | 8 | 8 | 0 | 0 | 0 | 7 | 1 |
| link of the calls | 20 | 17 | 0 | 3 | 0 | 20 | 0 |
| link that only DNS uses | 4 | 3 | 0 | 1 | 0 | 1 | 3 |

## Can it be repeated?

| Both rounds agree on | Of 40 pairs |
|---|---|
| Noticed or not | 39 |
| The same first suspect, rules | 39 |
| The same first suspect, simple comparison | 39 |

Other answers of the rules: v6 loss-weak-l4: ('link', 'L4') and None

## Runs that do not count

None.

## Every run

| Batch | Scenario | Broken part | Noticed after | Rules |  | Simple comparison |  |
|---|---|---|---|---|---|---|---|
| pilot-round-1 | full-l32 | L32 | 7.0 s | L32 (1) | right | L32 (0.975) | right |
| pilot-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| pilot-round-1 | loss-strong-l23 | L23 | 93.8 s | L23 (1) | right | L23 (1.0) | right |
| pilot-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| pilot-round-1 | checkout-busy | checkout | 2.5 s | checkout (1) | right | checkout (0.943) | right |
| pilot-round-1 | loss-weak-l28 | L28 | 11.4 s | L28 (1) | right | L28 (1.0) | right |
| pilot-round-1 | delay-weak-l33 | L33 | 6.4 s | — | no answer | L33 (0.859) | right |
| pilot-round-1 | delay-strong-l34 | L34 | 1.3 s | L34 (1) | right | L34 (0.987) | right |
| pilot-round-1 | dns-stop | dns | 1.1 s | dns (1) | right | dns (1.0) | right |
| pilot-round-1 | down-l21 | L21 | 6.0 s | L21 (1) | right | L21 (1.0) | right |
| pilot-round-2 | full-l32 | L32 | 6.7 s | L32 (1) | right | L32 (0.975) | right |
| pilot-round-2 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| pilot-round-2 | loss-strong-l23 | L23 | 48.5 s | L23 (1) | right | L23 (0.563) | right |
| pilot-round-2 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| pilot-round-2 | checkout-busy | checkout | 2.1 s | checkout (1) | right | checkout (0.948) | right |
| pilot-round-2 | loss-weak-l28 | L28 | 51.1 s | L28 (1) | right | L28 (0.711) | right |
| pilot-round-2 | delay-weak-l33 | L33 | 6.0 s | — | no answer | L33 (0.865) | right |
| pilot-round-2 | delay-strong-l34 | L34 | 0.8 s | L34 (1) | right | L34 (0.988) | right |
| pilot-round-2 | dns-stop | dns | 5.7 s | dns (1) | right | dns (1.0) | right |
| pilot-round-2 | down-l21 | L21 | 5.6 s | L21 (1) | right | L21 (0.986) | right |
| tuning-campus-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-campus-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-campus-round-1 | down-l28 | L28 | 3.4 s | L28 (0.623) | right | dns (0.912) | wrong |
| tuning-campus-round-1 | full-l22 | L22 | 3.0 s | L22 (1) | right | L22 (1.0) | right |
| tuning-campus-round-1 | dns-slow | dns | 0.8 s | dns (0.667) | right | dns (0.499) | right |
| tuning-campus-round-1 | checkout-busy | checkout | 5.7 s | checkout (1) | right | checkout (0.876) | right |
| tuning-campus-round-1 | loss-strong-l26 | L26 | 9.6 s | L26 (1) | right | L26 (0.836) | right |
| tuning-campus-round-1 | loss-weak-l23 | L23 | 14.4 s | L23 (1) | right | L23 (0.793) | right |
| tuning-campus-round-1 | delay-weak-l24 | L24 | 9.3 s | — | no answer | L24 (1.0) | right |
| tuning-campus-round-1 | delay-strong-l27 | L27 | 4.2 s | L27 (1) | right | L27 (1.0) | right |
| tuning-campus-round-2 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-campus-round-2 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-campus-round-2 | down-l28 | L28 | 3.5 s | L28 (0.623) | right | dns (0.912) | wrong |
| tuning-campus-round-2 | full-l22 | L22 | 3.3 s | L22 (1) | right | L22 (1.0) | right |
| tuning-campus-round-2 | dns-slow | dns | 1.2 s | dns (0.667) | right | dns (0.499) | right |
| tuning-campus-round-2 | checkout-busy | checkout | 1.1 s | checkout (1) | right | checkout (0.939) | right |
| tuning-campus-round-2 | loss-strong-l26 | L26 | 5.0 s | L26 (1) | right | L26 (0.68) | right |
| tuning-campus-round-2 | loss-weak-l23 | L23 | 94.9 s | L23 (0.54) | right | L23 (0.448) | right |
| tuning-campus-round-2 | delay-weak-l24 | L24 | 9.8 s | — | no answer | L24 (1.0) | right |
| tuning-campus-round-2 | delay-strong-l27 | L27 | 4.7 s | L27 (1) | right | L27 (1.0) | right |
| tuning-ring-round-1 | loss-weak-l28 | L28 | 70.2 s | L28 (1) | right | L28 (1.0) | right |
| tuning-ring-round-1 | dns-stop | dns | 5.0 s | dns (1) | right | dns (1.0) | right |
| tuning-ring-round-1 | delay-weak-l22 | L22 | 14.8 s | — | no answer | dns (0.486) | wrong |
| tuning-ring-round-1 | database-busy | database | 4.7 s | database (1) | right | database (0.921) | right |
| tuning-ring-round-1 | loss-strong-l24 | L24 | 8.9 s | L24 (1) | right | L24 (0.745) | right |
| tuning-ring-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-ring-round-1 | down-l25 | L25 | 2.7 s | L25 (0.968) | right | L25 (1.0) | right |
| tuning-ring-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-ring-round-1 | delay-strong-l26 | L26 | 1.1 s | L26 (1) | right | L26 (0.987) | right |
| tuning-ring-round-1 | full-l29 | L29 | 6.0 s | L29 (1) | right | L29 (1.0) | right |
| tuning-ring-round-2 | loss-weak-l28 | L28 | 69.0 s | L28 (1) | right | L28 (0.757) | right |
| tuning-ring-round-2 | dns-stop | dns | 3.8 s | dns (1) | right | dns (1.0) | right |
| tuning-ring-round-2 | delay-weak-l22 | L22 | 13.4 s | — | no answer | dns (0.488) | wrong |
| tuning-ring-round-2 | database-busy | database | 3.3 s | database (1) | right | database (0.936) | right |
| tuning-ring-round-2 | loss-strong-l24 | L24 | 42.6 s | L24 (1) | right | L24 (0.703) | right |
| tuning-ring-round-2 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-ring-round-2 | down-l25 | L25 | 6.4 s | L25 (0.968) | right | L25 (1.0) | right |
| tuning-ring-round-2 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| tuning-ring-round-2 | delay-strong-l26 | L26 | 4.7 s | L26 (1) | right | L26 (0.994) | right |
| tuning-ring-round-2 | full-l29 | L29 | 4.5 s | L29 (1) | right | L29 (0.975) | right |
| v6-round-1 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| v6-round-1 | down-l5 | L5 | 6.2 s | L5 (0.984) | right | L5 (1.0) | right |
| v6-round-1 | loss-weak-l4 | L4 | 26.0 s | L4 (0.957) | right | dns (0.822) | wrong |
| v6-round-1 | full-l3 | L3 | 10.9 s | L3 (1) | right | L3 (1.0) | right |
| v6-round-1 | loss-strong-l6 | L6 | 18.7 s | L6 (1) | right | L6 (1.0) | right |
| v6-round-1 | dns-slow | dns | 3.6 s | dns (0.667) | right | L4 (0.503) | wrong |
| v6-round-1 | delay-strong-l7 | L7 | 3.5 s | L7 (1) | right | L7 (0.987) | right |
| v6-round-1 | database-busy | database | 3.4 s | database (1) | right | database (1.0) | right |
| v6-round-1 | delay-weak-l2 | L2 | 8.0 s | — | no answer | L2 (1.0) | right |
| v6-round-1 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
| v6-round-2 | none-collectors | none | — | — | quiet, as it should be | — | quiet, as it should be |
| v6-round-2 | down-l5 | L5 | 3.7 s | L5 (0.984) | right | L5 (1.0) | right |
| v6-round-2 | loss-weak-l4 | L4 | — | — | not noticed | — | not noticed |
| v6-round-2 | full-l3 | L3 | 8.2 s | L3 (1) | right | L3 (0.988) | right |
| v6-round-2 | loss-strong-l6 | L6 | 6.1 s | L6 (1) | right | L6 (0.725) | right |
| v6-round-2 | dns-slow | dns | 1.0 s | dns (0.667) | right | L4 (0.503) | wrong |
| v6-round-2 | delay-strong-l7 | L7 | 5.8 s | L7 (1) | right | L7 (0.994) | right |
| v6-round-2 | database-busy | database | 5.7 s | database (1) | right | database (0.935) | right |
| v6-round-2 | delay-weak-l2 | L2 | 4.8 s | — | no answer | L2 (1.0) | right |
| v6-round-2 | none-traffic | none | — | — | quiet, as it should be | — | quiet, as it should be |
