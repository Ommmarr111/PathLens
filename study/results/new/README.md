# The second round on 12 other new networks

Every table is in [`results.md`](results.md), the plan and the pass marks are in [`ROUND-2.md`](../../ROUND-2.md). This page says where the numbers come from, why answers were lost, and what the round does not show.

## Result

All 16 pass marks are met.

| With everything visible, 96 faults | New engine | Engine of Phase 2 | Simple comparison |
|---|---|---|---|
| Right | **91 (95 %, range 88 to 98 %)** | 75 (78 %) | 83 (86 %) |
| Wrong part named | 0 | 4 | 9 |
| No answer, or not noticed | 5 | 17 | 4 |

On the same faults only the new engine was right 16 times, and only the engine of Phase 2 never (sign test, p = 0.00003). No false alarm in 24 control runs and 12.6 quiet hours.

## Where the numbers come from

| What | Value |
|---|---|
| Frozen version (engine, tools, plan, pass marks) | commit `bf5d959a16ff2674167c4b820749de7d086a9b9e` |
| Number that the networks were drawn from | `160361766010`, the first check run of the frozen commit |
| The 12 networks | commit `ae1706e` |
| Commit of the runs | `d0445cb1ae92583d64781c035c4a57f3d0e14774` |
| Runs | GitHub Actions run `51869385224`, Dec 26, 2026, 00:15 to 02:02 UTC |
| New engine | branch `engine-0.3`, commit `0665a72`, rules 0.3.0 |
| Engine of Phase 2 | commit `989d5ad` of `main` |

**One file changed after the freeze.** The first start (GitHub run `51869252095`) stopped before any lab was up. A test of the tools drew the networks again in an empty folder, without the older networks that the rule about shapes needs. The test now gets them: 4 lines in `study/test_study.py`. The networks were not drawn again. This command shows that file and nothing else:

```
git diff --stat bf5d959 d0445cb -- . ':!study/networks/new-*' ':!study/networks/drawn-new.json' ':!study/results'
```

All 120 runs count, so none was repeated. The independent witness saw the logged fault in every run, and nothing broken between the runs.

Two GitHub jobs are marked as failed, `new-tree-1` and `new-mesh-2`. In each of them one packet loss was noticed so late that the evidence was built after the repair. The plan says that such a run still counts. One of the two got a right answer, the other got none. The first round had the same two marks.

The right, wrong and missed answers of the new engine at level 1 were counted a second time from the stored answers, without `score.py`. The numbers are the same.

The tables again, from the stored evidence (needs docker), and the causes below:

```
bash study/tables.sh study/results/new
python3 -I study/results/new/causes.py
```

## Why answers were lost

Found after the test, with [`causes.py`](causes.py). All 5 lost answers are a packet loss of 2 %:

| Faults | What happened |
|---|---|
| 4 | No incident opened. The detector did not see enough slow or failed requests in 3 minutes |
| 1 | Noticed after 168 s, so the evidence was built 50 s after the repair, and the engine gave no answer |

So these are limits of the detector, not of the rules.

## What the three changes did

| Change | Effect in this round |
|---|---|
| Limit for a slow link: 5 ms and half of its normal time | All 12 delays of 15 ms are right. The engine of Phase 2 answered none of them. The ping time rose by 12.9 to 15.1 ms |
| The DNS server or its link | 4 delays on the server's own link are right. The engine of Phase 2 blamed the server for all 4. All 6 slow DNS programs are right with both engines |
| An answer without router pings | 30 right, 13 one of two, 0 wrong. As delivered, the engine of Phase 2 gives no answer at all |

**The third change has a price.** The engine of Phase 2 gets 36 right and 7 wrong when it may skip the missing pings. The new one names the cause alone in 30 cases. The other 6 are slow DNS programs, where it now says "the server or its link", because without pings nothing tells them apart. It also says so in the 7 cases that the old one gets wrong.

## With less data

- **Without router pings 49 of the 92 noticed faults get no answer.** They are slow, lossy or broken links. They need a ping, or another check, to be found.
- Port counters read every 30 s are as good as every second here. With the pings gone, the only link fault they show is a full link, and that lasts long enough.
- **With half of the routers silent the new engine is wrong in 11 of 920 answers, with 25 % reporting in 19 of 920.** All 30 are a broken link of the calls, and a router is named in its place.

## Limits

- **New networks, but the same kinds and sizes of faults as in the first round.** That round gave us the ideas and the limits for the three changes. So this round shows that they hold on other networks. It does not show how the engine handles other delays or other faults.
- The links of the lab answer a ping in about 0.1 ms and hardly vary. On a real long-distance link a rise of 5 ms can be normal. Only the second half of the rule (half of the normal time) protects against that, and it is not tested here.
- **A delay at the network card of the DNS server is blamed on its link**, in 10 of 10 stored cases of the first round. The card is one end of that link.
- The links that only DNS uses need the setting `Evidence:ExtraHosts`, as in the first round. 14 of the 91 right answers are on such links.
- One fault at a time, 4 to 8 routers, one shortest way between every two hosts, one service.
- These 12 networks have now been seen. The next change of the engine needs new ones.
