# 1 s against 5 min (NW-15)

Why one-second telemetry catches short bursts that five-minute polling misses (Proposal §4 Objectives).
The two microburst scenarios (Fault 8) ran on the lab: five TCP bursts of 2 s each on a 10 Mbit/s link, about
15 s apart. Both readings come from the same samples, so both see the same traffic.

![Link utilisation of L2 and L3, read every second and as a 5-minute average](burst-resolution.svg)

| Link | Highest utilisation, every second | Highest 5-minute average | Seconds at ≥ 95 % | Slowest uptime probe | Highest 5-minute average of the probe |
|---|---|---|---|---|---|
| L2 | 99.8 % | 4.0 % | 5 | 50.2 ms | 7.9 ms |
| L3 | 100.1 % | 3.8 % | 5 | 58.0 ms | 7.9 ms |

- Every second, each burst shows as a full link. Averaged over five minutes the link looks about 4 % busy, far
  below any threshold.
- The 5-minute value is the highest of every possible polling moment, so the comparison favours the poller.
- checkout slows down only for about a second at a time (without bursts the probe takes about 5 ms), so the
  effect on users is small in this scenario.

**Setup.** One run per link on Dec 22, 2026, on a cloud machine, not on the team's lab host; without cAdvisor,
postgres_exporter and the platform. Quiet time before the runs was 300 s and 31 s instead of the catalogue's
420 s, which does not matter here because each run uses another link. The four microburst runs of the evaluation
batch (NW-16, Dec 24) gave the same picture: 100 % every second, about 4 % over five minutes
([results](../phase2-results/README.md)). The command:

```bash
python3 scripts/faults/burst_resolution.py <batch>/fault_log.json <output folder>
```
