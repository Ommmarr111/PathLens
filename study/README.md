# The generalization study

**This page is the first round. The second round, with a changed engine, is in [`ROUND-2.md`](ROUND-2.md).**

Can PathLens find the cause of a fault on networks that it has never seen, and what happens when some of the measurements are missing?

**This page is written before the test networks exist.** After the freeze nothing on it changes. Results go to `study/results/`.

This branch is never merged. `backend/`, `ai-service/` and the files of the lab are the same as on `main`, and every run checks that.

## What is tested

- **The diagnosis engine of Phase 2, unchanged:** the rules of `backend/config/rules.json` 0.2.0, with every limit as it is.
- **The simple comparison** (`scripts/evaluation/biggest_change.py`), "blame what changed most". It is a yardstick, not an opponent: there is no pass mark for beating it.

One setting of PathLens differs from its default, `Evidence:ExtraHosts` ([`compose.yaml`](compose.yaml)). By default the evidence holds the links of the two calls and the link of the DNS server itself. On v6 that is every link. On other networks it misses links that only DNS lookups use, and a fault there can never be named. The setting adds the routers between the application and the DNS server that no call crosses. One rule gives the value for every network, from the network file alone (`extra_hosts` in [`networks.py`](networks.py)). It is a setting that PathLens already has, not new code.

## Networks

| | Networks | Runs |
|---|---|---|
| Tuning | v6, the network of the pilot, a generated ring, a generated campus | 10 runs each, all of it twice |
| Test | 3 trees, 3 rings, 3 campus networks with two cores, 3 meshes | 10 runs each, 120 in total |

[`networks.py`](networks.py) draws them. Nobody picks or rejects a network by hand.

- 4 to 8 routers. The three networks of a kind have three different sizes.
- The client, the application, the database and the DNS server hang on four different routers, drawn at random.
- Exactly one shortest way joins every two of these hosts. Traffic takes it in both directions. A drawing that breaks this rule is drawn again.
- Links between routers have 10 or 20 Mbit/s, the links of the hosts 100. Names, addresses, port order and the direction of each link are drawn too.

[`lab.py`](lab.py) turns the lab of v6 into such a network. For v6 itself it gives back exactly the files of `main`, and for the pilot network exactly those of the pilot; a test checks the first.

The test networks come from one number, and **the number does not exist before the freeze**: it is the id that GitHub gives to the first check run of the frozen version. Nobody can choose it.

## The ten runs of a network

[`faults.py`](faults.py) gives every network the same roles. Chance decides the places and the order.

| Runs | What happens | Right answer |
|---|---|---|
| 6 | One link: 200 ms delay, 15 ms delay, 5 % loss, 2 % loss, full, down | That link |
| 1 | The DNS server is stopped, or answers 300 ms late | The DNS host |
| 1 | The database is busy, or the application host is busy | That host |
| 1 | Nothing is broken: twice the normal traffic | No incident |
| 1 | Nothing is broken: the collectors of one router restart | No incident |

- The links are drawn from **all links that traffic of the service crosses**, also those that only DNS lookups use, and each fault gets another link. A full link needs a link of at most 20 Mbit/s, so it is always one between routers.
- Each variant of the two host faults comes on 6 of the 12 test networks.
- Every fault lasts **180 s**, after 420 quiet seconds. PathLens stores its evidence about 65 s after it opens an incident. In the pilot, faults of 60 s ended before that moment, and the evidence showed the repair as well.
- 15 ms delay stays below the limit of the rules (20 ms). We know that and keep it: the 12 weak delays are expected misses.

## Levels of data

[`levels.py`](levels.py) takes values out of the stored evidence and asks the unchanged engine again, so every level sees the same faults.

| Level | What the engine sees |
|---|---|
| 1 | Everything |
| 2 | No pings from the routers |
| 3 | No pings from the routers, and port counters only every 30 s |
| 4 | Application and host data only |
| Silent routers | Only 75, 50 or 25 % of the routers report pings and counters. Drawn 10 times for each run |
| Side checks | Port counters alone, every second and every 30 s. Everything but the trace of our own fault tool |

- The service checks (uptime from the client, and DNS) stay at every level except in the side checks.
- Levels 2 to 4 have two forms. **As delivered:** the hidden pings are marked as missing, and PathLens then refuses to answer. **Left out:** the evidence has no such pings, which shows what the same rules can still find.
- Every 30 s: the port values are worked out again from the counters as a collector would read them every 30 s. The moment of its first reading is drawn for each run.
- **The trace of our own fault tool.** We make loss and delay with a queue on the broken port, and Linux counts the packets that this queue drops. A real cable does not tell its router what it loses. PathLens reads one of the port's two queues, by chance, so in some runs this count points at the right link. The rehearsal showed it: one of four right answers at level 2 rested on it. So every level except 1 is without this count. Level 1 keeps it, because it is what PathLens saw live, and a side check shows level 1 without it.
- With nothing hidden, the engine must repeat every answer that it gave live. If one differs, no table is written.

## Pass marks

| Measure | Pass mark |
|---|---|
| Right first suspect, of all 96 faults, at level 1. Wrong, no answer and not noticed all count as 0 | at least 80 % (77) |
| The same without the trace of our own fault tool (see above) | at least 80 % |
| Level 2, hidden pings left out | more right answers than application data alone (level 4) and than port counters alone |
| Level 3, hidden pings left out | more right answers than level 4 and than port counters alone every 30 s |
| Right when one part is named, at each of the levels 1 to 4, always shown with the coverage | at least 90 % |
| False alarms in the 24 runs where nothing is broken | at most 1 |
| False alarms in the quiet time between the runs | at most 1 |

Reported without a pass mark: PathLens beside the simple comparison, right minus wrong, silent routers, wrong answers with a confidence of 0.8 or more, detection times, and level 1 without the links that only DNS uses. We call PathLens better than the simple comparison only when it is ahead on right answers **and** on right minus wrong.

Ranges are 95 %, calculated over the runs and over the 12 networks. The wider one is shown.

### What we expect

Written down before any test network exists:

- **About 79 of 96 right at level 1, so the pass mark of 77 can go either way.**
  - The 12 weak delays are not named. That leaves 84.
  - 2 % loss is sometimes not noticed within 3 minutes, above all on links that only DNS lookups use. The application sends one small lookup per request, so few requests suffer. In all runs so far, 4 of 7 such faults went unnoticed on links of the DNS lookups, and 1 of 6 on links of the calls. That may cost about 3 more.
  - 200 ms delay on the DNS server's own link looks exactly like a slow DNS server, because it is the same delay at the other end of one cable. The rules then name the DNS server, and we count that as wrong. That may cost 1 or 2.
- As often right as the simple comparison, and far less often wrong.
- With half of the routers silent, about two of three noticed faults are still right.
- Without router pings, PathLens as delivered gives no answer at all.
- At level 4 the rules find the 24 host faults and little else.
- **The 90 % will probably be missed at levels 2 to 4.** Without the pings, a broken link to the DNS server looks like a broken DNS server. On the tuning networks 12 of 14 named parts were right at levels 2 and 3, and 8 of 10 at level 4.

## When does a run count?

Decided by [`score.py`](score.py), without looking at the answers:

- A run counts when the fault runner completed it and the **independent witness** ([`witness.py`](witness.py)) saw exactly the logged fault. The witness reads the Linux kernel every 3 s, and PathLens never gets its notes.
- A whole batch counts when `lab-check.sh` passes, the independence check passes ([`independence.sh`](independence.sh): the engine is that of `main`, and it cannot see the answers), nothing was broken between the runs, and at least 99 % of the one-second values are there.
- What does not count is repeated and listed. What counts is never repeated.
- A fault that is noticed so late that PathLens builds the evidence after the repair still counts. The check reports it.
- The first incident of a run is scored. A second one during the same fault is reported, and it is not a false alarm.

## The tuning networks

The rehearsal used the four tuning networks, twice each, with the same tools as the test ([`results/tuning`](results/tuning/results.md)).

- 28 of 32 faults right, none wrong, 4 without an answer. The four are the weak delays.
- Both rounds gave the same answer in 39 of 40 runs. The other one is 2 % loss on the DNS server's link, which was noticed once and not the second time.
- No false alarm in 8 control runs per round. Every check of every batch passed.

These numbers are not a result about new networks: we built the tools with them.

What the rehearsal and the dry run changed in the tools, never in PathLens: the repair command for a broken link to a host, the machine image (`ubuntu-26.04`), and the trace of the fault tool, which is now taken out.

## The freeze

1. The tuning networks run, and a dry run of 12 made-up networks tries every shape. Until then the tools may change. The rules, their limits and the simple comparison may not.
2. One commit holds the tools, this page and [`versions.json`](versions.json), the exact digest of every image. That is the frozen version.
3. The first check run of that commit gives the number. The 12 networks and their fault lists are drawn from it and committed, together with `networks/drawn.json`, which names the frozen commit and the number.
4. The 12 networks run, side by side, each on its own GitHub machine.

After step 2 nothing changes. Anyone can check that: this command must print nothing.

```
git diff --stat <frozen commit> <commit of the runs> -- . ':!study/networks/test-*' ':!study/networks/drawn.json' ':!study/results'
```
If a bug forces a change, new test networks are drawn, and the first results are still reported.

## Versions and settings

| What | Where it is fixed |
|---|---|
| PathLens: code, rules, detector, evidence settings | commit `989d5ad` of `main` (Phase 2, evaluated on Dec 25); only `Evidence:ExtraHosts` differs |
| Every image, also those that our Dockerfiles build on | [`versions.json`](versions.json), checked at the start of every run |
| Python packages of the tools | [`requirements.txt`](requirements.txt), Python 3.12 |
| Machine | GitHub `ubuntu-26.04`, 4 processors, 16 GB. The exact image and kernel are in `host.txt` of each batch |
| Networks and faults | `networks/<name>/topology.yaml` and `plan.json` |
| Analysis | only the rules run live (`ANALYSIS_AUTO_ANALYZERS=rules`); the AI service gets no request |

## Do it again

```
# The same 12 networks and fault lists from the same number
python3 study/networks.py test <number>

# On GitHub: workflow "Evaluation batch (NW-16)", on this branch, with the names of the networks. About 2 hours.
gh workflow run evaluation-batch.yml --ref generalization-study -f networks="test-tree-1 test-ring-1" -f rounds=1

# The results of a run into the repository
python3 study/fetch.py <run id> study/results/<name>

# Every table again, from the stored evidence (needs docker)
bash study/tables.sh study/results/<name>
```

A batch holds the evidence, the answers of the engine, the fault log, the notes of the witness, the port counters behind the evidence, and what every check said. The one-second values of everything are in the artifacts of the GitHub run for 90 days.
