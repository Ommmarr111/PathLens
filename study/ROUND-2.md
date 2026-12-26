# Second round: the engine with three changes

The first round ([`README.md`](README.md), [results](results/test/README.md)) tested the engine of Phase 2 on 12 networks that it had never seen. It lost answers in three places. The engine now has one change for each of them, and this round tests it on **12 other new networks**.

**This page is written before those networks exist.** After the freeze nothing on it changes. Everything that it does not mention is as in the first round.

## What changed in PathLens

Branch `engine-0.3`, decision D-089, `rules.json` 0.3.0. It is not on `main`.

| Seen in the first round | Change |
|---|---|
| Without router pings the engine refuses, always | It answers from what is left, and says that the pings are missing. It blames the database only when the calls did not lose more time outside it |
| Every wrong answer: a link that only DNS uses is broken, and the DNS server is named | Slow pings over the link to the DNS server count against the link. Without any ping over that link, and with the server's container running, the engine names both with the same confidence |
| 12 delays of 15 ms without an answer | A link is slow from 5 ms and half of its normal ping time on. The limit was 20 ms |

The first round and the tuning networks gave the ideas and the limits, so the new engine is not scored on them.

## What changed in the experiment

- **The slow DNS server.** The first round delayed everything at the server's network card `dns:eth0`. That card is one end of the link, and the same delay at the other end counts as a broken link. No measurement tells the two apart. Now the DNS program itself is slow: it stands still for 0.3 s, works for 20 ms, and so on. The kernel of the server still answers pings at once. **The new engine blames the link for the old fault, in 10 of 10 stored cases.** We say that wherever we report this round.
- **Three analyzers see the same evidence:** the new engine, live; the engine of Phase 2 (`main` at `989d5ad`) and the simple comparison, afterwards, on the stored evidence ([`levels.py`](levels.py)).
- **An answer can name two parts.** When the new engine gives its first two suspects the same confidence, that is one answer with two parts. It counts as *one of two* when the cause is among them, else as wrong. **It never counts as right.** The two other analyzers never say this, so their first suspect counts, as in the first round.
- **Data as delivered.** The new engine gets levels 2 to 4 as PathLens delivers them, with the pings marked as missing. The engine of Phase 2 always refuses then, so it also gets the evidence with the missing pings left out. That is its better case, and the comparison uses it.

## Pass marks

| Measure | Pass mark |
|---|---|
| Right, of all 96 faults, at level 1. One of two, wrong, no answer and not noticed all count as 0 | at least 80 % (77) |
| The same without the trace of our own fault tool | at least 80 % |
| Better than the engine of Phase 2 at level 1, on the same faults | more often right, and p below 0.05 in the sign test |
| Better than the engine of Phase 2 at level 2, with the gap left out for that one | the cause is named (alone or as one of two) at least as often, and fewer wrong answers |
| Level 2, and level 3 | more right answers than level 4 and than port counters alone |
| Right when one part is named, at each of the levels 1 to 4, always shown with the coverage | at least 90 % |
| The answer holds the cause, alone or as one of two, at each of the levels 1 to 4 | at least 90 % |
| False alarms in the 24 runs where nothing is broken | at most 1 |
| False alarms in the quiet time between the runs | at most 1 |

The comparison with the simple comparison is reported without a pass mark, as before.

### What we expect

- About 93 of 96 right at level 1. The rest are losses of 2 % that nobody notices, or that are noticed after the repair.
- The engine of Phase 2 about 79, as in the first round, and a little more because it can name a slow DNS program.
- Without router pings about 30 right and 15 one of two. More is not possible for these rules: a slow, lossy or broken link of the calls leaves no trace that names one link.
- No false alarm. The detector did not change.

## Networks

`python3 study/networks.py new <number>`: 3 trees, 3 rings, 3 campus networks and 3 meshes, by the same rules, with the names `new-...`. The number is again the id of the first check run of the frozen version.

**New means new.** The script draws again when a network has the shape of an older one: the same links between the routers, and the four hosts at the same places, whatever the names. It compares with every network in `study/networks`, and with the new ones before it. A mesh of 4 routers has only one shape, which is used up, so new meshes have 5 to 8. The first round had no such rule, and its `test-campus-1` has the shape of `tuning-campus`. That did not help the engine of the first round, which was finished before both were drawn. The new engine was built after we had seen both.

## Before the freeze

- **The stored evidence.** Both engines answered the 158 noticed faults of the first round and of the tuning networks again. Every right answer of the old engine stayed right, except the 10 delays at `dns:eth0` described above.
- **A short trial in the lab** (GitHub run 51865327018): three made-up networks (`trial-tree-1`, `trial-campus-2`, `trial-mesh-1`, number 0), each with the slow DNS program and one control run. The witness saw every fault, and nothing broken between the runs. DNS lookups went from about 0.25 ms to 117 to 128 ms, and no link became slower. The new engine named the DNS server in 3 of 3 cases when it saw everything, and the server or its link without router pings. No false alarm. Nothing in the engine or the tools changed after it, except the rule about shapes above.

## The freeze

One commit holds the engine, the tools and this page. Then the networks are drawn and committed, with `networks/drawn-new.json`, and the 120 runs start. This must print nothing:

```
git diff --stat <frozen commit> <commit of the runs> -- . ':!study/networks/new-*' ':!study/networks/drawn-new.json' ':!study/results'
```

The images are those of the first round ([`versions.json`](versions.json)), and every run checks them.

## Do it again

As in the first round, on the branch `generalization-study-2`:

```
python3 study/networks.py new <number>
gh workflow run evaluation-batch.yml --ref generalization-study-2 -f networks="new-tree-1 new-ring-1" -f rounds=1
python3 study/fetch.py <run id> study/results/new
bash study/tables.sh study/results/new
```

The tables of the first round belong to its own branch, `generalization-study`. The tools here score three analyzers and do not write them again.
