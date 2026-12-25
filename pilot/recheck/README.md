# Recheck of the pilot evidence, Dec 25, 2026

Done after the pilot, to decide about the five proposed changes. No new fault run, and no change to `backend/`. The engine and the simple comparison read changed copies of the 33 stored incidents.

| Evidence | Rules: right, wrong, no answer | Simple: right, wrong, no answer |
|---|---|---|
| As it is | 29, 0, 4 | 30, 2, 1 |
| The router on the way to DNS as an extra host | 31, 0, 2 | 32, 1, 0 |
| The way to DNS as a call path | 30, 1, 2 | 32, 1, 0 |
| All router pings marked as missing | 0, 0, 33 | 10, 16, 7 |
| 75 % of the routers report, 330 cases | 269, 0, 61 | 277, 38, 15 |
| 50 % of the routers report, 330 cases | 218, 1, 111 | 224, 79, 27 |
| 25 % of the routers report, 330 cases | 151, 4, 175 | 154, 131, 45 |
| No router reports | 4, 1, 28 | 4, 21, 8 |

- **DNS.** L22 was not measured in the pilot. Its readings here are those of L33 under the same fault, so this shows that the engine can use them, not how accurate it is. `Evidence:ExtraHosts=dns,D` brings L22 into the evidence without a code change. `Evidence:DependsOn=database,dns` does it too, but then a slow DNS server is blamed on its link: `dns-delay` becomes wrong.
- **Silent routers.** A silent router loses its pings and its port counters. The routers are drawn at random, 10 times for each incident. When no ping is left, the pings are left out; when they are only marked as missing, the engine refuses every time by design.

## The evidence window and the repair

The back-end stores the evidence 60 to 65 s after an incident opens. Faults of 60 s were noticed after 1 to 9 s, so in all 12 runs with a link down or full the evidence reached 1 to 8 s past the repair. With 90 s faults it happened once in 21 runs. The slowest detection was 28.5 s, so a fault of 180 s is still there when the evidence is stored.

Five incidents closed while the fault was still there: `loss-l21`, `loss-l26`, `loss-l34`, `loss-2-l21` and, by less than a second, `delay-15-l21`. A longer fault can therefore open a second incident in the same run.

## Run it again

Extract each `pilot/results/part-<n>.tar.xz` into `<parts>/part-<n>`, then from the repository root:

```
python3 pilot/recheck/variants.py <parts> <out>
dotnet run -c Release --project pilot/recheck/replay -- backend/config/rules.json <out> > answers.json
python3 pilot/recheck/count.py <out> answers.json
```
