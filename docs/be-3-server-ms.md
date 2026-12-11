# BE-3: where `server_ms` comes from

Spike for Technical Baseline §7.3 (Execution Plan BE-3, T-09). Decision recorded as D-027.

## Decision (updated 2026-12-10, D-036)

**B is used** (`server_ms_source = pg_log`) as a **documented deviation** from Baseline §7.3:
criteria 1, 3, 4 and 5 pass on the lab, but criterion 2 (logging overhead) is not met reliably
(7.8 % to 35.7 %, 0.04 to 0.34 ms, seven runs). The reasons, the numbers and the known limitation
this leaves in `outside_db_ms` are in "Lab re-run" below, so a reader can judge it.

### First decision (2026-12-04, D-027), without the lab

**C stays** (`server_ms = client_ms − Σ latest a-end probe RTT on the path`, `server_ms_source = estimated`).
B (PostgreSQL JSON log) passed four of the five criteria but not criterion 2: statement logging
added about 19 % to the median `client_ms`, against a limit of 10 %. The rule in Baseline §7.3 is
"B is used only if all of these pass", so `ServerTime:Source` stays `estimated`, statement logging
stays off, and T-17b is not built.

The criteria were measured without the lab. They are re-measured on the lab once checkout runs
there (NW-7), because there `client_ms` also holds the trip through R2, R1 and R3, so the same
overhead is a smaller share of it. If B then passes all five, B is enabled (T-17b). Until then, C.

## How it was measured

- **Where:** the no-lab Compose (`docker compose --profile no-lab`) on a GitHub-hosted runner:
  checkout, its demo database `postgres:17-alpine` (PostgreSQL 17.12), Collector, Tempo, back-end.
  One host, so one clock (V19). No routers between checkout and the database.
- **Tool:** `.github/scripts/be3-spike.py`, run by `.github/workflows/be3-spike.yml`.
  Run: https://github.com/Ommmarr111/PathLens/actions/runs/47389584471 (artifact `be3-spike` has
  every number, every span and the S2 log).
- **Load:** each phase = a fresh demo database, a warm-up, `pg_stat_statements_reset()`, then
  100 `POST /checkout` calls = 200 DB CLIENT spans (each call runs a SELECT and an INSERT).
- **Order:** S1 (logging off), S2 (logging on), S1, S2, S1, S2, S1: 4 baseline phases and 3 logging
  phases, so that drift on the runner cancels out. The first try with one S1 before and one after
  S2 showed the two baselines 20 % apart, too noisy to judge a 10 % limit.
- **`client_ms`:** the DB CLIENT span duration read back from Tempo, rounded to 3 decimals as the
  back-end does.

## Results

| Criterion (Baseline §7.3) | Limit | Measured | Pass |
|---|---|---|---|
| 1. DB spans `measured` | ≥ 95 % | 100 % (600 of 600) | yes |
| 2. Logging overhead on median `client_ms` | ≤ 10 % | 19.5 % (median of phase medians 0.465 → 0.556 ms; pooled 19.8 %) | **no** |
| 3. ≥ 60 min of log within the disk budget | 1 GiB (D-028) | 244 MB at most (4 hourly files × 61 MB) | yes |
| 4. Read 60 minutes of log | ≤ 1 s | 0.42 s for 62 MB (5 calls per second, D-028) | yes |
| 5. Mean of B against the `pg_stat_statements` mean | within 20 % | 0.0817 ms against 0.0747 ms: 9.5 % | yes |

Phase medians of `client_ms`: logging off 0.547, 0.447, 0.453, 0.477 ms; logging on 0.668, 0.556,
0.541 ms. Every logging phase is above at least three of the four baselines, so the overhead is real, not
noise: about 0.09 ms per statement. Without the lab a DB call takes only about 0.5 ms, so 0.09 ms is
a large share; on the lab it will be a smaller one, which is why the lab re-run can change the result.

Other numbers:

- S4: 3,389 bytes of log per checkout call (6 lines), so 61 MB per hour at 5 calls per second.
- S5: the read was timed in Python (one pass, JSON-parse only lines with a trace comment): 147 MB/s.
  The back-end reader would be C#; this is a conservative stand-in.
- Criterion 3 holds up to 21 checkout calls per second, criterion 4 up to 11.9.

## Demo load and disk budget (D-028)

No document fixed these two numbers; the spike first used them as assumptions, then they were
agreed and confirmed (D-028). The spike also reports the highest load each criterion allows, so a change can be
checked without a new run.

| Number | Value | Status |
|---|---|---|
| Demo load | 5 `POST /checkout` per second | Agreed by Omar; George confirmed the `client` load generator's rate (Dec 4) |
| Disk budget for the database log | 1 GiB | Agreed by Omar |

## How B was defined for the spike (D-027)

The real log showed something the documents did not foresee: checkout uses Npgsql's extended
protocol, so PostgreSQL logs **three lines per statement**, `parse`, `bind` and `execute`, each with
its own duration and the same trace comment (600 of 600 spans). For the spike:

- **`server_ms` = parse + bind + execute**, the whole time the server spent on the statement
  (mean 0.168 ms). Execute alone (mean 0.082 ms) would leave half of the database's work out and
  count it as network.
- **Check 2 (one statement)** = exactly one `execute` line for the span, and at most one `parse`
  and one `bind`. Otherwise `ambiguous`.
- **Check 3 (inside the span)**: from the earliest line's start (its timestamp minus its duration)
  to the latest line's timestamp, with 1 ms tolerance, the timestamp precision (V19).
- **Criterion 5** compares the mean of the `execute` durations with the `pg_stat_statements`
  mean, because `pg_stat_statements` counts execution time only (planning is not tracked by
  default: general PostgreSQL knowledge, `pg_stat_statements.track_planning` is off unless set). Comparing the parse + bind + execute sum with it would compare two different things.
  This reads criterion 5 more narrowly than its words ("the mean of B"); flagged here, to be
  confirmed by the team.

These definitions are the ones B uses since D-036 (`PgLogStatement`, `PgLogServerTimeSource`).

## Lab re-run (2026-12-10, D-036)

- **Where:** the full Compose with `--profile lab` on GitHub-hosted runners: `checkout-app` and
  `database-app` in the lab nodes' network namespaces (D-034), so every DB call crosses R2, R1 and
  R3 (traceroute in each run: 10.0.5.1, 10.0.2.1, 10.0.3.2, 10.0.6.10). br_netfilter on, as in CI.
- **Tool and method:** the same script and order as above (S1, S2, S1, S2, S1, S2, S1; 100 calls a
  phase). Runs 1 to 3 on commit `1918f78`, run 4 on `1c21093`, run 5 on `3024bcc`, run 6 on `9f5ed61`, run 7 on `ac859c1` with the demo load stopped (same spike, same order):
  [48579251623](https://github.com/Ommmarr111/PathLens/actions/runs/48579251623),
  [48580782933](https://github.com/Ommmarr111/PathLens/actions/runs/48580782933),
  [48580788374](https://github.com/Ommmarr111/PathLens/actions/runs/48580788374),
  [48583103502](https://github.com/Ommmarr111/PathLens/actions/runs/48583103502),
  [48585098169](https://github.com/Ommmarr111/PathLens/actions/runs/48585098169),
  [48858560963](https://github.com/Ommmarr111/PathLens/actions/runs/48858560963),
  [48861853956](https://github.com/Ommmarr111/PathLens/actions/runs/48861853956).

| Criterion | Limit | Run 1 | Run 2 | Run 3 | Run 4 | Run 5 | Run 6 | Run 7 |
|---|---|---|---|---|---|---|---|---|
| 1. DB spans `measured` | ≥ 95 % | 100 % | 100 % | 100 % | 100 % | 100 % | 100 % | 100 % |
| 2. Logging overhead on median `client_ms` | ≤ 10 % | 7.8 % | **11.1 %** | **13.9 %** | **19.5 %** | **32.3 %** | **32.6 %** | **35.7 %** |
| 2. Same, in ms (reported, not a limit) | | 0.040 | 0.089 | 0.074 | 0.160 | 0.252 | 0.344 | 0.236 |
| 3. ≥ 60 min of log within 1 GiB | | 244 MB | 244 MB | 244 MB | 244 MB | 244 MB | pass | pass |
| 4. Read 60 minutes of log | ≤ 1 s | 0.44 s | 0.70 s | 0.33 s | 0.75 s | pass | pass | pass |
| 5. Mean of B against `pg_stat_statements` | ≤ 20 % | 10.3 % | 9.1 % | 10.5 % | 9.8 % | pass | pass | pass |

Median of phase medians of `client_ms` (logging off → on): 0.509 → 0.549, 0.806 → 0.895,
0.533 → 0.607, 0.820 → 0.981, 0.779 → 1.031, 1.055 → 1.399, 0.661 → 0.898 ms.

**Why the lab did not change the result as D-027 expected.** The lab's routers are network
namespaces on one host: each hop adds about 0.005 ms (traceroute), so a DB call on the lab is still
about 0.5 to 0.8 ms. The relative overhead stayed near 10 %, and two of three runs failed the old
limit.

**What was tried, in order (all recorded in D-036).** After runs 1 to 3, criterion 2 was first
changed to an absolute limit (≤ 0.1 ms); run 4 then measured 0.160 ms and failed that too. The
limit was put back to its original text instead of being moved again.

**Why B is used anyway (D-036, decided by Omar).**
- C does not work on the lab: about 71 % of records are `out_of_bounds` (full-stack CI job, idle
  lab), so without B `outside_db_ms`, the Proposal's main measurement, is never reported.
- B does what it is for: with 5 ms netem on L3 the median `outside_db_ms` rose by 5.1 ms while
  `server_ms` stayed flat (next section).
- The criterion protects the demo app from a noticeable slowdown; 0.04 to 0.34 ms per statement at
  5 calls per second is not noticeable.

**Known limitation (to state in the report and to the supervisor).** PostgreSQL writes each log
line after the step's duration was taken, so the logging cost is in `client_ms` but not in
`server_ms`. `outside_db_ms` therefore includes about 0.04 to 0.34 ms of logging overhead per
statement. On an idle lab that is a large share of the median (about 0.54 ms); against a fault
(+5 ms with netem) it is small. The overhead also varies with the runner: the logging-off baselines
alone differ by up to 30 % between phases of one run.

## B in the back-end, checked on the lab (T-17b, D-036)

CI job "Full stack on the lab" (run [48583103608](https://github.com/Ommmarr111/PathLens/actions/runs/48583103608)),
with about 5 checkout calls per second from `client`:

- 100 of 100 trace records `measured`, `outside_db_ms = client_ms − server_ms`.
- T-17b "Done when" (Baseline §10): 5 ms netem delay on R1 eth1 (L3, towards the database).
  Medians before → with netem: `client_ms` 0.851 → 6.016, `outside_db_ms` 0.539 → **5.650** ms,
  `server_ms` 0.295 → 0.362 ms. The delay shows up outside the database, not inside it.

## What else the spike confirmed (no lab)

| Check | Result |
|---|---|
| V13: span in the SQL comment | The comment carries the DB CLIENT span's own `span_id`: all 600 spans matched their log lines (D-012) |
| V18: what the DB CLIENT span covers | All three log lines of every statement fall inside its span |
| V20: one SQL statement per command | 600 of 600 spans had exactly one `execute` line |
| V19: clock and precision | One host clock in Compose; log timestamps have millisecond precision |

## What changed in the setup

- Statement logging is on by default since D-036 (`DEMO_DB_LOG_MIN_DURATION_MS=0`), because B
  needs it; the back-end uses B (`SERVER_TIME_SOURCE=pg_log`). Before D-036 it was off.
- The log keeps 2 to 3 hours instead of 24 (service `database-log-cleanup`), and
  `log_parameter_max_length=0` keeps parameter values out of it.
- The read-only log mount in the back-end stays (DO-6), ready for the lab re-run.

## Re-running on the lab

`.github/workflows/be3-spike.yml` runs the script on the lab (`--profile lab`, `DB_SERVICE=database-app`,
`CHECKOUT_URL=http://localhost:8081`). The same script still runs without the lab with
`--profile no-lab` and the defaults (`database-nolab`).
