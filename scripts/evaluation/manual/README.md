# Manual baseline: how to diagnose by hand

You get the incidents of a finished fault batch and find the cause in Grafana, without the rule engine or the AI. Your answers and times are compared with theirs (Execution Plan §4).

**Rules**

- Do not open the artifact `evaluation-batch`, the log of the batch's run on GitHub, or the PathLens UI. They show the answers.
- Use only this Grafana: the dashboard, and **Explore** for more metrics (Prometheus) or requests (Tempo).
- About 10 minutes for each incident. If you cannot tell, answer `none`.
- Best is somebody who did not build the rule engine or the AI. If it is one of them, the results must say so.

## Start

Needs Docker, nothing else. The platform may keep running: this Grafana is on port 3001.

1. On GitHub, open the run of **Evaluation batch (NW-16)**. Ask somebody else for the link to the artifact `operator` if you can, so that you do not see the log. Unzip it, for example into `C:\pathlens-operator`.
2. In the repository root, in PowerShell:

   ```powershell
   $env:DATA = "C:/pathlens-operator"
   docker compose -f scripts/evaluation/manual/compose.yaml up -d
   docker compose -f scripts/evaluation/manual/compose.yaml run --rm operator ali
   ```

   The last word is your name (letters, digits and `-`). In Bash the first line is `export DATA=/path/to/operator`.

3. For each incident press Enter, open the Grafana link, and type the suspects, best first, for example `L3 R3`. The clock stops there. Then say how sure you are, and why in one sentence.

`Ctrl+C` stops. The same command goes on with the next incident. The first 14 or so cover every kind of fault once, so that is a good place to stop if time is short.

## Finish

Send the folder `answers` to whoever scores the batch. They copy its files next to the bundles and run `scripts/evaluation/evaluate.py` again.

```powershell
docker compose -f scripts/evaluation/manual/compose.yaml down -v
```

## What the panels show

| Panel | Where it comes from |
|---|---|
| GET /products, time and success | One request a second from `client` through R1, R2 to `checkout`, which asks `database` through R2, R1, R3 |
| DNS lookup | One question a second from R1 to `dns` for the name of the database |
| CPU | `checkout` and `database` may use half a core each, so 50 is the most they reach |
| Utilisation, queue drops, loss, RTT | Each link from both ends. A probe goes one hop only |
