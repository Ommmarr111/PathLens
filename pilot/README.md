# Pilot: today's engine on a network it has never seen

**Written before the first run.** Nothing on this page changes after the runs start; results go to `pilot/results/`.

Question: does the diagnosis engine of Phase 2, without any change, find the cause of a fault on a network that nobody tuned it for?

This branch is never merged. It replaces the lab files of v6 with those of the pilot network. `backend/` and `ai-service/` are the same as on `main`, and every run checks that.

## The network

Drawn by [`make_network.py`](make_network.py), not chosen by a person. The script tries the seeds 1, 2, 3 and so on, and takes the first network that meets these conditions: 8 routers, 10 links between them, at most 4 of those on one router, one single shortest way from every router to every host, a call from client to checkout over at least 2 router links and from checkout to the database over at least 3, one link that both calls share, one link that only the DNS lookups use, and at least 2 spare links. That was seed 2515.

| | v6 | Pilot |
|---|---|---|
| Routers, links | 3, 6 | 8, 14 |
| Shape | A tree, one way to everywhere | Three rings, more than one way |
| Links from client to checkout | 3 | 5: L23, L34, L26, L33, L31 |
| Links from checkout to the database | 4 | 5: L31, L33, L32, L21, L28 |
| Links between checkout and the DNS server | 3, all but its own on the calls above | 5, and L22 is on no other call |
| Links that no call uses | none | 4: L25, L27, L29, L30 |
| Speed of the links between routers | 10 Mbit/s | 10 or 20 Mbit/s |
| Names, addresses, port order, which end is first | | All new |

The same as in Phase 2: the application, the load, the machine type, the images, the scrape times, the fault commands, the detector values and `rules.json`.

## Networks that we mean to support

- Routed IP networks: every link joins two ports, each with its own address. Any shape, 3 to 8 routers.
- One fixed way for each call, and the same way back. When a link breaks, the traffic does not move to another one.
- One application with one database, one DNS server and one client.
- One fault at a time: delay, loss, a full link, a link that is down, slow or stopped DNS, a busy database, a busy application host.

Outside: switches and VLANs, several ways used at once (ECMP), routing protocols that change the way, NAT, VPN and tunnels, wireless, several services, several faults at once.

## The 40 runs

[`plan.json`](plan.json) has every run with its true cause. The ports, the weak faults, the spare links and the order are drawn from the same seed.

| Group | Runs | What happens | Right answer |
|---|---|---|---|
| Link on a call | 20 | Each of the 5 router links on the two calls: 200 ms delay, 5 % loss, full, down | That link |
| Link to a host | 3 | The links of client, checkout and database, one fault each | That link |
| Link that only DNS uses | 2 | L22: 200 ms delay, down | That link |
| Weak | 5 | 15 ms delay on 2 links, 2 % loss on the same 2, short bursts on 1 | That link |
| Host | 4 | DNS stopped, DNS slow, database busy, application host busy | That host |
| Control: spare link | 3 | A link that no call uses: delay, full, down | No incident |
| Control: nothing broken | 3 | Twice the traffic (2 runs), the collectors of one router restart | No incident |

## Is the true cause independent of the evidence?

The true cause is the command that the fault runner executed, written down by the runner. It is not read from any metric. Four checks, on every part:

1. **A second witness.** [`witness.py`](witness.py) reads the queue rules, the port flags and the running programs from the Linux kernel every 3 s. PathLens and Prometheus never get these notes. During each run it must see exactly the logged fault, and nothing between the runs.
2. **The network is the one in the file.** The engine and the scoring both read `topology.yaml`, so a wrong file would fool both. `lab-check.sh` follows every way hop by hop on the running network.
3. **The engine cannot see the answer.** [`independence.sh`](independence.sh): same code as `main`, no container can open the fault list or the log, and no evidence bundle contains a fault command, a scenario or a run number.
4. **The scoring does not help.** We deal the true causes out again at random. The score must fall to what luck gives.

One limit stays: on this level of data the ping that measures a link starts at the router where we put the fault. That is not a leak, but it makes the diagnosis easy. The study takes these pings away later.

## Success criteria

**A. The experiment works.** All must hold, or we repair the experiment and repeat the pilot.

- `lab-check.sh` passes, and at least 99 % of the one-second values are there in the quiet time.
- At least 38 of 40 runs complete.
- The witness agrees with the fault log in every run, and all three independence checks pass.

**B. The engine generalizes to this network.** The targets of the full study, on all 34 faults, also the weak ones and the ones that we expect to miss.

| Measure | Target |
|---|---|
| Main score: right, of all faults. Not noticed, no answer and wrong all count as 0 | at least 80 % (28 of 34) |
| Right, when one single part is named | at least 90 % |
| Coverage: one part named, of the noticed faults | reported |
| False alarms in the 6 control runs | none |
| False alarms in the quiet time between runs | none |

If A holds and B does not, the misses decide which of the 12 changes are needed. One network cannot prove that PathLens generalizes; it can only show that it does not, and why.

## What we expect

From reading the code, before the runs:

- **L22 (2 runs): no answer.** The evidence holds only links on the two calls and the link of the DNS server itself. On v6 that was every link. Here L22 is missing from it. The audit had not found this.
- **15 ms delay (2 runs): noticed on L33, but L33 not named.** The detector starts at 15 ms for the whole request, the rules at 20 ms for one link.
- **2 % loss and short bursts (3 runs): may not be noticed.**
- **The other 27: right.** No control raises an alarm.

That would be 27 to 30 of 34, so 79 to 88 %.

## Also recorded

The simple comparison ("blame what changed most") answers the same incidents. From the stored evidence we also run the same engine without the router pings, and with application and host data only. That is a first look at the second half of the question, not a pass mark.
