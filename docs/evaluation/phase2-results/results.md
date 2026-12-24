# Evaluation results

Written by `scripts/evaluation/evaluate.py`; how it counts is in its first lines.

- **rules:** 0.2.0
- **ai:** prompt-v2 gemini-3.5-flash-lite
- **simple:** 1

`simple` blames whatever changed most (`biggest_change.py`). It replaces the diagnosis by a person (D-086) and is not one.

## Detection

| Completed runs | Detected | Median time to detect | Longest | False positives | Extra incidents |
|---|---|---|---|---|---|
| 28 | 26/28 (93 %) | 4.5 s | 12.0 s | 0 | 0 |

Not detected, so no analyzer could answer: run-0021 (f8-microburst-l3), run-0028 (f8-microburst-l3).

## Comparison on the 26 runs that every analyzer answered

| Analyzer | First suspect right | In the first 3 | Layer right | Refused | Invalid | Network blamed in faults 6 and 7 | Same answer in both repeats | Median time | Longest time |
|---|---|---|---|---|---|---|---|---|---|
| rules | 26/26 (100 %) | 26/26 (100 %) | 26/26 (100 %) | 0 | 0 | 0/4 (0 %) | 13/13 (100 %) | 0.2 ms | 19.3 ms |
| ai | 26/26 (100 %) | 26/26 (100 %) | 26/26 (100 %) | 0 | 0 | 0/4 (0 %) | 13/13 (100 %) | 6.1 s | 8.7 s |
| simple | 25/26 (96 %) | 26/26 (100 %) | 25/26 (96 %) | 0 | 0 | 0/4 (0 %) | 12/13 (92 %) | 0.1 ms | 0.2 ms |

## First suspect right, per fault

| Fault | Runs | Detected | rules | ai | simple |
|---|---|---|---|---|---|
| 1 `link_loss` | 4 | 4 | 4/4 (100 %) | 4/4 (100 %) | 4/4 (100 %) |
| 2 `link_delay` | 4 | 4 | 4/4 (100 %) | 4/4 (100 %) | 4/4 (100 %) |
| 3 `link_congestion` | 4 | 4 | 4/4 (100 %) | 4/4 (100 %) | 4/4 (100 %) |
| 4 `link_down` | 4 | 4 | 4/4 (100 %) | 4/4 (100 %) | 4/4 (100 %) |
| 5 `dns_failure` | 4 | 4 | 4/4 (100 %) | 4/4 (100 %) | 3/4 (75 %) |
| 6 `db_overload` | 2 | 2 | 2/2 (100 %) | 2/2 (100 %) | 2/2 (100 %) |
| 7 `cpu_saturation` | 2 | 2 | 2/2 (100 %) | 2/2 (100 %) | 2/2 (100 %) |
| 8 `microburst` | 4 | 2 | 2/2 (100 %) | 2/2 (100 %) | 2/2 (100 %) |

## Every run

| Run | Scenario | Expected | Detected after | rules | ai | simple |
|---|---|---|---|---|---|---|
| run-0001 | f6-db-overload | node database | 3.8 s | node database ✓ | node database ✓ | node database ✓ |
| run-0002 | f8-microburst-l2 | link L2 | 3.3 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0003 | f5-dns-stop | node dns | 2.1 s | node dns ✓ | node dns ✓ | node dns ✓ |
| run-0004 | f1-loss-l3 | link L3 | 12.0 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0005 | f5-dns-stop | node dns | 1.9 s | node dns ✓ | node dns ✓ | node dns ✓ |
| run-0006 | f4-down-l2 | link L2 | 6.8 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0007 | f1-loss-l2 | link L2 | 1.6 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0008 | f4-down-l2 | link L2 | 6.5 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0009 | f5-dns-delay | node dns | 1.3 s | node dns ✓ | node dns ✓ | node dns ✓ |
| run-0010 | f7-cpu-checkout | node checkout | 1.2 s | node checkout ✓ | node checkout ✓ | node checkout ✓ |
| run-0011 | f4-down-l3 | link L3 | 5.2 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0012 | f3-congestion-l2 | link L2 | 5.0 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0013 | f2-delay-l2 | link L2 | 2.9 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0014 | f2-delay-l3 | link L3 | 2.8 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0015 | f3-congestion-l3 | link L3 | 7.7 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0016 | f5-dns-delay | node dns | 5.6 s | node dns ✓ | node dns ✓ | link L4 ✗ |
| run-0017 | f2-delay-l2 | link L2 | 5.6 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0018 | f8-microburst-l2 | link L2 | 5.5 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0019 | f6-db-overload | node database | 4.4 s | node database ✓ | node database ✓ | node database ✓ |
| run-0020 | f3-congestion-l3 | link L3 | 3.9 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0021 | f8-microburst-l3 | link L3 | not detected | — | — | — |
| run-0022 | f7-cpu-checkout | node checkout | 5.7 s | node checkout ✓ | node checkout ✓ | node checkout ✓ |
| run-0023 | f2-delay-l3 | link L3 | 4.6 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0024 | f1-loss-l2 | link L2 | 9.5 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0025 | f1-loss-l3 | link L3 | 9.4 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0026 | f3-congestion-l2 | link L2 | 4.3 s | link L2 ✓ | link L2 ✓ | link L2 ✓ |
| run-0027 | f4-down-l3 | link L3 | 2.2 s | link L3 ✓ | link L3 ✓ | link L3 ✓ |
| run-0028 | f8-microburst-l3 | link L3 | not detected | — | — | — |
