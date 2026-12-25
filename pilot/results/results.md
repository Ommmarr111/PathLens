# Pilot results

Written by `pilot/score.py`. The ranges are 95 % Wilson ranges; all runs are on one network, so they say nothing about other networks.

|  | Rules | Simple comparison |
|---|---|---|
| Faults noticed | 33 of 34 (97 %, range 85 to 99 %) | same incidents |
| Main score: right, of all faults | 29 of 34 (85 %, range 70 to 94 %) | 30 of 34 (88 %, range 73 to 95 %) |
| Coverage: one part named, of the noticed faults | 29 of 33 (88 %, range 73 to 95 %) | 32 of 33 (97 %, range 85 to 99 %) |
| Abstention: no answer, of the noticed faults | 4 of 33 (12 %, range 5 to 27 %) | 1 of 33 (3 %, range 1 to 15 %) |
| Right, when one part is named | 29 of 29 (100 %, range 88 to 100 %) | 30 of 32 (94 %, range 80 to 98 %) |
| Second score: right minus wrong | 29 | 28 |
| Wrong with a confidence of 0.8 or more | 0 | 1 |
| False alarms in the control runs | 0 of 6 (0 %, range 0 to 39 %) | same incidents |
| False alarms between the runs | 0 in 4.3 quiet hours | same incidents |
| Right by luck (causes dealt out again) | 11 % | 12 % |

## By group

| Group | Runs | right | wrong | no answer | not noticed | false alarm | quiet, as it should be | simple: right |
|---|---|---|---|---|---|---|---|---|
| host | 4 | 4 |  |  |  |  |  | 4 |
| link on a call | 20 | 20 |  |  |  |  |  | 19 |
| link that only DNS uses | 2 |  |  | 2 |  |  |  |  |
| link to a host | 3 | 3 |  |  |  |  |  | 3 |
| weak | 5 | 2 |  | 2 | 1 |  |  | 4 |
| control: nothing broken | 3 |  |  |  |  |  | 3 |  |
| control: spare link | 3 |  |  |  |  |  | 3 |  |

## Every run

| Part | Scenario | Group | True cause | Noticed after | Rules said | Rules | Simple said | Simple |
|---|---|---|---|---|---|---|---|---|
| 1 | full-l26 | link on a call | link L26 | 6.5 s | link L26 (1) | right | link L26 (0.974) | right |
| 1 | loss-l21 | link on a call | link L21 | 4.4 s | link L21 (1) | right | link L21 (0.769) | right |
| 1 | none-traffic-1 | control: nothing broken | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 1 | down-l32 | link on a call | link L32 | 3.3 s | link L32 (1) | right | link L32 (1.0) | right |
| 1 | delay-l26 | link on a call | link L26 | 3.0 s | link L26 (1) | right | link L26 (0.993) | right |
| 1 | full-l33 | link on a call | link L33 | 2.9 s | link L33 (1) | right | link L33 (0.987) | right |
| 1 | down-l21 | link on a call | link L21 | 5.8 s | link L21 (1) | right | link L21 (1.0) | right |
| 1 | full-l32 | link on a call | link L32 | 5.6 s | link L32 (1) | right | link L32 (0.987) | right |
| 1 | loss-2-l33 | weak | link L33 | 28.5 s | link L33 (1) | right | link L33 (0.637) | right |
| 1 | dns-delay | host | node dns | 3.4 s | node dns (0.667) | right | node dns (0.499) | right |
| 1 | delay-15-l33 | weak | link L33 | 3.3 s | — | no answer | link L33 (0.855) | right |
| 1 | full-l34 | link on a call | link L34 | 3.2 s | link L34 (1) | right | link L34 (1.0) | right |
| 1 | down-l33 | link on a call | link L33 | 1.1 s | link L33 (1) | right | link L33 (1.0) | right |
| 1 | burst-l21 | weak | link L21 | — | — | not noticed | — | not noticed |
| 2 | db-overload | host | node database | 4.2 s | node database (1) | right | node database (0.923) | right |
| 2 | delay-l33 | link on a call | link L33 | 3.4 s | link L33 (1) | right | link L33 (0.992) | right |
| 2 | none-traffic-2 | control: nothing broken | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 2 | down-l22 | link that only DNS uses | link L22 | 2.2 s | — | no answer | — | no answer |
| 2 | loss-l26 | link on a call | link L26 | 16.8 s | link L26 (1) | right | link L26 (0.86) | right |
| 2 | delay-l32 | link on a call | link L32 | 1.7 s | link L32 (1) | right | link L32 (0.988) | right |
| 2 | loss-2-l21 | weak | link L21 | 16.5 s | link L21 (1) | right | link L21 (0.705) | right |
| 2 | loss-l34 | link on a call | link L34 | 16.4 s | link L34 (1) | right | link L34 (0.679) | right |
| 2 | cpu-checkout | host | node checkout | 1.2 s | node checkout (1) | right | node checkout (0.932) | right |
| 2 | full-l25 | control: spare link | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 2 | delay-l21 | link on a call | link L21 | 3.0 s | link L21 (1) | right | link L21 (0.987) | right |
| 2 | down-l34 | link on a call | link L34 | 2.9 s | link L34 (0.857) | right | node database (0.566) | wrong |
| 2 | down-l29 | control: spare link | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 3 | none-collectors | control: nothing broken | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 3 | delay-l22 | link that only DNS uses | link L22 | 0.2 s | — | no answer | node database (1.0) | wrong |
| 3 | down-l26 | link on a call | link L26 | 5.0 s | link L26 (1) | right | link L26 (1.0) | right |
| 3 | delay-l31 | link to a host | link L31 | 4.7 s | link L31 (1) | right | link L31 (0.992) | right |
| 3 | delay-15-l21 | weak | link L21 | 14.6 s | — | no answer | link L21 (1.0) | right |
| 3 | delay-l30 | control: spare link | none | — | — | quiet, as it should be | — | quiet, as it should be |
| 3 | full-l21 | link on a call | link L21 | 9.3 s | link L21 (1) | right | link L21 (0.975) | right |
| 3 | delay-l34 | link on a call | link L34 | 2.2 s | link L34 (1) | right | link L34 (0.992) | right |
| 3 | dns-stop | host | node dns | 2.1 s | node dns (1) | right | node dns (1.0) | right |
| 3 | loss-l33 | link on a call | link L33 | 6.9 s | link L33 (1) | right | link L33 (0.642) | right |
| 3 | loss-l28 | link to a host | link L28 | 26.7 s | link L28 (1) | right | link L28 (0.815) | right |
| 3 | down-l23 | link to a host | link L23 | 1.6 s | link L23 (1) | right | link L23 (1.0) | right |
| 3 | loss-l32 | link on a call | link L32 | 16.3 s | link L32 (1) | right | link L32 (0.397) | right |
