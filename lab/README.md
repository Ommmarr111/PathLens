# Lab

Lab Compose, traffic shaping (tc tbf), lab-check and fault runs. Owner: George.

`topology.yaml` is fixed and reflects the built lab. It is the single source of truth for node, interface and link names. Do not copy or edit it.

## Start

From the repository root, with `.env` in place (see `/compose.yaml`):

```bash
docker compose --profile lab up -d --build
```

The lab is part of `/compose.yaml` (`include`, D-031). Every lab service is in profile `lab`; never combine it with `--profile no-lab`.

At start (D-032):

- `lab-firewall` runs `allow-lab-forwarding.sh` once on the host network: a DOCKER-USER rule so routed traffic between lab subnets (10.0.0.0/21) can cross Docker's internal bridges. It then exits; that is expected.
- Every node runs `apply-tbf.sh` (rates from its `TBF` variable, equal to `capacity_mbps` in `topology.yaml` on both ends of each link) and `apply-routes.sh` (static routes; every host reaches every other host).
- `checkout-app` and `database-app` (the real checkout and PostgreSQL) run in the network namespace of the nodes `checkout` and `database` and start once their routes are in place (D-034). checkout answers on `http://localhost:8081`.
- node_exporter (with `--collector.qdisc`) and blackbox_exporter run in each router's network namespace; Prometheus scrapes them over `management`.
- postgres_exporter runs in R3's namespace and reads the lab database (10.0.6.10) over L6; Prometheus scrapes it at `pathlens-r3:9187` (D-037).

## Checks

- `python3 -m unittest discover -s scripts/tests`: `compose.yaml` interfaces, IPs, subnets and shaping rates against `topology.yaml`.
- CI job "Lab network": starts the nodes, pings every host pair, checks both paths with traceroute, the tbf rates, iperf3 on L2 and L3, the qdisc metric, checkout's spans in Tempo, and the L2, L3, L6 counters under requests from `client`.
