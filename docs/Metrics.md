# PathLens: Network Team Answers to Back-End Requirements

Nov 21, 2026 · Network team (Ali Mohamed, George Amged) · topology v6
**Updated Dec 1, 2026 (synchronized with the Phase 1 Technical Baseline v1.1)**

## Status

The team settled on topology v6 (v5 without `gateway`, `cache` and their links `L1` and `L8`). R1, R3 and R5 are answered. R2 has every metric name, label and query fixed. The real Prometheus sample files can only come from the running lab, so they follow.

|ID|Item|Status|Where|
|---|---|---|---|
|R1|topology.yaml|Done (v6)|Attached `topology.yaml`; summary in section R1|
|R2|Metrics catalogue|Names, labels and queries done; real samples after the lab runs|Section R2|
|R3|Packet-loss measurement|Done: blackbox ICMP per hop (8 series)|Section R3|
|R5|Trace contract and service placement|Done: two services|Section R5|

The diagram (`pathlens_topology_v6.png`) shows the same topology.

## R1. topology.yaml

The attached file has 7 nodes, 12 interfaces and 6 links in the shape you proposed (`version: 1`). Link IDs and IPs are unchanged from v5, so there is no `L1` and no `L8` (intentional).

|Group|Nodes|Notes|
|---|---|---|
|Routers|`R1` (core), `R2`, `R3`|per-hop probes run here|
|Services|`checkout`, `database`|node id = service name|
|Other hosts|`client`, `dns`|`client` generates load, `dns` is the resolver; neither is a traced service|

|Link|Ends|Capacity|
|---|---|---|
|`L2`|`R1:eth0` to `R2:eth0`|10 Mbit|
|`L3`|`R1:eth1` to `R3:eth0`|10 Mbit|
|`L4`|`R1:eth2` to `dns:eth0`|100 Mbit|
|`L5`|`R2:eth1` to `checkout:eth0`|100 Mbit|
|`L6`|`R3:eth1` to `database:eth0`|100 Mbit|
|`L7`|`R1:eth3` to `client:eth0`|100 Mbit|

What to know before you code against it:

**R1 interface names changed from your v6 draft.** The draft kept the v5 names (`R1:eth1` to `R1:eth4`). With `L1` gone, Docker numbers R1's interfaces `eth0` to `eth3`, as in the table. `fault_log.json` targets must use these names.

**Additive field:** `subnet` on links (`LN` is `10.0.N.0/24`). Ignore it if you do not need it.

**IDs:** interface ID is `Device:ifname`, unique across the file. Every link has exactly two ends (`a`, `b`).

- **Aliases** hold the node ID, the container name and every IP of the node. No alias or IP appears on two nodes.
- **Capacity:** each `capacity_mbps` equals the rate applied with `tc tbf` on both ends of the link at lab start, so utilisation is measured rate divided by `capacity_mbps`.
- **Management traffic:** Prometheus and your back end run on a separate management network. Its interfaces are not in the file.
- The `ethN` names match the built lab; topology.yaml is fixed.

I checked the file with a script against the lab definition: IDs are unique, both ends of every link point back to it, every IP sits in its link's subnet, every interface's shaping rate equals its link capacity, all node pairs are reachable, and the R5 paths come out of the graph exactly as documented below.

## R2. Metrics catalogue

All metrics come from standard exporters: node_exporter and blackbox_exporter per node, and cAdvisor for per-container CPU. Prometheus scrapes a filtered set every 1 s (router interface counters, qdisc drops, cAdvisor CPU and memory, ICMP hop probes) and everything else every 15 s, and keeps data for 7 days.

Labels:

- Interface series (`node_network_*`) carry `node` (a node ID from `topology.yaml`) and `device` (the ifname, so the interface ID is `node:device`).
- Hop-probe series carry `src` (probing router), `src_if` (the interface ID, e.g. `R1:eth0`) and `dst` (the neighbour node).
- Container series (cAdvisor) carry `name` (the container name). Container names are aliases in topology.yaml and can differ from the node ID (for example r1 for R1, dnsmasq for dns); the back-end maps them through the alias table.

|Canonical name|Entity|Prometheus metric|PromQL (example)|Unit|
|---|---|---|---|---|
|`loss_pct`|router interface, e.g. `R1:eth0`|`probe_success`|`(1 - avg_over_time(probe_success{src_if="R1:eth0"}[10s])) * 100`|percent|
|`latency_ms`|router interface, e.g. `R1:eth0`|`probe_icmp_duration_seconds`|`probe_icmp_duration_seconds{phase="rtt",src_if="R1:eth0"} * 1000`|ms|
|`tx_bps`|interface, e.g. `R1:eth0`|`node_network_transmit_bytes_total`|`rate(node_network_transmit_bytes_total{node="R1",device="eth0"}[5s]) * 8`|bit/s|
|`rx_bps`|interface, e.g. `R1:eth0`|`node_network_receive_bytes_total`|`rate(node_network_receive_bytes_total{node="R1",device="eth0"}[5s]) * 8`|bit/s|
|`util_pct`|link, measured at its a-end router interface (e.g. L2 at `R1:eth0`)|`tx_bps` for a→b, `rx_bps` for b→a|`bps / (capacity_mbps * 1e6) * 100`, per direction|percent|
|`cpu_pct`|node, e.g. `checkout`|`container_cpu_usage_seconds_total`|`rate(container_cpu_usage_seconds_total{name="checkout"}[5s]) * 100`|percent|
|`mem`|node (container)|cAdvisor memory metric (name confirmed on the running lab, V3)|instant value|bytes|
|`qdisc_drops`|interface|(metric name confirmed on the running lab, V5)|rate over 5 s|drops/s|
|`container_up`|node, e.g. `checkout`|`container_last_seen` or `up`|container visible or not|0 or 1|
|`dns_lookup_s`|`dns`|`probe_dns_lookup_time_seconds`|lookup time and success|seconds|
|`uptime_pct`|`checkout`|`probe_success` (HTTP from `client`)|`avg_over_time(probe_success{job="uptime_checkout"}[1h]) * 100`|percent|
|`carrier` (optional)|interface, e.g. `R1:eth0`|`node_network_carrier`|needs `--collector.netclass`; drops on `link_down`|0 or 1|

The `mem` and `qdisc_drops` metric names are filled in only after the lab checks V3 and V5. No guessed names.

Notes:

- **CPU comes from cAdvisor, not node_exporter.** node_exporter inside a container shows the whole Docker host, so a CPU fault on `checkout` would appear on every node. cAdvisor reports per container.
- **Loss resolution:** each scrape sends one probe, so a 10 s window moves in 10 % steps. Use a 30 s window to see losses of a few percent.

**Utilisation** is not stored: you compute it with the capacity from `topology.yaml`.

**Real samples are still missing.** A real Prometheus response cannot exist before the lab runs, so I will not hand you invented ones. As soon as the lab is up, I send one file per metric (`samples/<canonical_name>.json`), produced with this call:

```
curl -s 'http://<prometheus>:9090/api/v1/query_range' \
  --data-urlencode 'query=<PromQL from the table>' \
  --data-urlencode 'start=<UTC start>' --data-urlencode 'end=<UTC end>' \
  --data-urlencode 'step=1' > samples/<canonical_name>.json
```

The actual names and labels are checked on the running lab before I send those files; if anything differs from this table, I tell you at once.

## R3. Packet-loss measurement

Loss is measured per hop with blackbox ICMP probes. A blackbox_exporter runs next to each router and probes the direct neighbour's IP out of one interface, so each loss series belongs to the interface the probe leaves from (the same interface `tc netem` is applied to). It is not end to end only.

|Series entity (`src_if`)|Probe target|Peer (`dst`)|Link|
|---|---|---|---|
|`R1:eth0`|10.0.2.2|`R2`|`L2`|
|`R2:eth0`|10.0.2.1|`R1`|`L2`|
|`R1:eth1`|10.0.3.2|`R3`|`L3`|
|`R3:eth0`|10.0.3.1|`R1`|`L3`|
|`R1:eth2`|10.0.4.10|`dns`|`L4`|
|`R1:eth3`|10.0.7.10|`client`|`L7`|
|`R2:eth1`|10.0.5.10|`checkout`|`L5`|
|`R3:eth1`|10.0.6.10|`database`|`L6`|

Prometheus scrapes each probe every second with the `icmp` module (one echo per scrape). `loss_pct` is `1 - avg_over_time(probe_success)` over a window you choose.

The series to walk along each call path, in order:

1. `client` to `checkout`: `R1:eth3`, `R1:eth0`, `R2:eth1`
2. `checkout` to `database`: `R2:eth1`, `R2:eth0`, `R1:eth1`, `R3:eth1`

Three things to know:

- **Fault targets use the same IDs.** Loss injected with `tc netem` on `R1:eth1` appears first in the series `R1:eth1`, and `fault_log.json` names `R1:eth1` as the target.
- **ICMP is a round trip.** Netem on `R1:eth1` also delays or drops the replies R1 sends to R3, so `R3:eth0` shows loss too. Take the series in the direction of the call path.
- **Host hops** (router to host) are one link each, so a loss on `R2:eth1` points to `L5` and `checkout`.

## R5. Trace contract and service placement

Yes to the JSON shape in R5, with two services: `checkout` and `database`. These names are the exact `from` and `to` values and the `services` entries in `topology.yaml`. The `database` keeps the name `database`.

|Service|Node|IP|Attached to|
|---|---|---|---|
|`checkout`|`checkout`|10.0.5.10|`R2:eth1` (L5)|
|`database`|`database`|10.0.6.10|`R3:eth1` (L6)|

The call flow is `client` to `checkout`, then `checkout` to `database`:

1. `client` to `checkout`: crosses R1 and R2 (links L7, L2, L5). `client` is a load generator, not a service in `topology.yaml`; see open item 1.
2. `checkout` to `database`: crosses R2, R1 and R3 (links L5, L2, L3, L6).

What follows from the placement:

- **Shared links:** both calls cross `L2` and `L5`. A fault there affects both; a fault on `L3` or `L6` affects only the database call.
- Trace records exist only for checkout to database; client is not traced.
- **DNS:** in Phase 1 checkout connects to the database by IP (10.0.6.10), so DNS is not on the request path and there is no dns_ms. DNS faults are evaluated in Phase 2.
- **Service name:** your sample says `orders-db`. The lab service stays `database`; please use `database` in your sample.

The back-end reads traces from Tempo; the lab only needs the OTel Collector endpoint. R6 is cancelled.

## Open items for the meeting

Three points need a yes or a change from you before the formats freeze:

1. Closed. Traces start at checkout; one record per checkout-to-database call.
2. **R4 targets.** Fault 6 (`db_overload`) is layer `database`, target `database`. Fault 7 (`cpu_saturation`) is layer `application`, target `checkout`. Fault 5 (`dns_failure`) is layer `dns`, target `dns`. Network faults use interface IDs from the table in R1. `fault_log.json` itself follows in week 2. Layers: application (Fault 7), database (Fault 6), dns (Fault 5), network (link faults: target is the interface ID, the link is derived).
3. **Capacities:** 10 Mbit on `L2` and `L3`, 100 Mbit on every other link.

R2 samples follow from the running lab. Scrape interval and retention are fixed above. R6 is cancelled. The cache and gateway nodes are out of this version; if a cache returns later it is an additive change (one node, one link, one service name).

---

## Change log

**Dec 1, 2026**: synchronized with the Phase 1 Technical Baseline v1.1. These edits are applied in the Project copy. The team master in the repository is not yet updated.

- **R1:**
  - **M-01:** ethN names match the built lab.
- **R2:**
  - **M-02:** scrape set and retention.
  - **M-03:** cAdvisor `name` via aliases.
  - **M-04:** util_pct per direction from the a-end.
  - **M-05:** `mem` and `qdisc_drops` rows; names pending lab checks V3 and V5.
- **R5:**
  - **M-06:** traces only for checkout to database.
  - **M-07:** DNS not on the request path in Phase 1.
  - **M-08:** R6 cancelled.
- **Open items:**
  - **M-09:** item 1 closed.
  - **M-10:** layers.
  - **M-11:** closing paragraph.
- **Formatting cleanup only:** removed PDF-conversion artifacts (split words, split tables and code blocks). No other wording changes.
