# The test on 12 new networks

Every table is in [`results.md`](results.md). This page says where the numbers come from and why answers were lost.

## Where the numbers come from

| What | Value |
|---|---|
| Frozen version (tools, plan, pass marks, image versions) | commit `e70ae07f417936d1acc3e92706de4064aca1033e` |
| Number that the networks were drawn from | `51848755678`, the first check run of the frozen commit |
| The 12 networks, and the commit of the runs | `f2f41c519a74deb3d95e17dfdcd7dc86042158e0` |
| Runs | GitHub Actions run `51848853986`, Dec 25, 2026, 21:13 to 23:01 UTC |
| PathLens | commit `989d5ad` of `main`; only `Evidence:ExtraHosts` differs |

All 120 runs count, so none was repeated. This command prints nothing, so no tool and no pass mark changed between the freeze and the runs:

```
git diff --stat e70ae07 f2f41c5 -- . ':!study/networks/test-*' ':!study/networks/drawn.json' ':!study/results'
```

Two GitHub jobs are marked as failed, `test-campus-2` and `test-tree-3`. In each of them one packet loss was noticed so late that the evidence was built after the repair. The plan says that such a run still counts. One of the two got a right answer, the other got none.

The tables again, from the stored evidence (needs docker), and the causes below:

```
bash study/tables.sh study/results/test
python3 -I study/results/test/causes.py
```

## Why answers were lost

Found after the test, with [`causes.py`](causes.py). With everything visible, 19 of 96 faults were not right:

| Faults | What happened | Why |
|---|---|---|
| 12 | A delay of 15 ms got no answer | The ping time rose by 12.7 to 15.1 ms. The rules need 20 ms. |
| 5 | A delay of 200 ms on the DNS server's own link was blamed on the DNS server | Our slow DNS server gives the same evidence: the pings over that link and the lookups are both slow. The right link was the second suspect all 5 times. |
| 1 | A loss of 2 % was not noticed | No incident opened. |
| 1 | A loss of 2 % was noticed after 165 s and got no answer | The evidence was built 45 s after the repair. |

With less data, every wrong answer has the same cause. All 10 wrong answers at levels 2, 3 and 4 name the DNS server when a link that only DNS uses is broken.

## Limits

- 77 is the lowest number that passes. The range is 71 to 87 %, so the test does not prove that PathLens is right for at least 80 % of the faults on any network.
- The 15 faults on links that only DNS uses need the setting `Evidence:ExtraHosts`. Without it these links are not in the evidence, so at most 68 of 96 could be right.
- We make the DNS server slow at its network card. A DNS server with a slow program would have normal pings, and this test does not contain one.
- One fault at a time, 4 to 8 routers, one shortest way between every two hosts, one service.
- Found after the test: `test-campus-1` has the same shape as `tuning-campus`, with other names, speeds and faults (4 routers leave few shapes). The engine was finished before both were drawn, so this network was new to the engine, but not to us. Without it 70 of 88 are right (80 %, rounded up from 79.5 %).
- These 12 networks have now been seen. A changed engine needs new ones.
