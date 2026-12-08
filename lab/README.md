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
- node_exporter (with `--collector.qdisc`) and blackbox_exporter run in each router's network namespace; Prometheus scrapes them over `management`.

## Checks

- `python3 -m unittest discover -s scripts/tests`: `compose.yaml` interfaces, IPs, subnets and shaping rates against `topology.yaml`.
- CI job "Lab network": starts the nodes, pings every host pair, checks both paths with traceroute, the tbf rates and the qdisc metric.
