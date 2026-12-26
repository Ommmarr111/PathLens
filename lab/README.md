# Lab

Lab Compose, traffic shaping (tc tbf), lab-check and fault runs. Owner: George.

`topology.yaml` is fixed and reflects the built lab. It is the single source of truth for node, interface and link names. Do not copy or edit it.
Its `label` is the name PathLens shows, and `monitoring` says which service is watched, where its users sit, and which database and DNS server it uses (D-091). For another network, write another file: see [Another network](#another-network).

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
- `blackbox-client` runs in `client`'s network namespace; Prometheus asks it every second for `GET /products` on checkout (job `uptime_checkout`, NW-10, D-063). `client` is on `management` only for this scrape.
- `dnsmasq` is the DNS server on the node `dns` (records in `lab/dnsmasq.conf`). checkout connects to `database` by name and asks it on every request; `blackbox-r1` probes it every second (job `dns_lookup`). `docker stop dnsmasq` is a DNS fault with the node and L4 still up (NW-11, D-064).
- `checkout` and `database` (the apps) may use half a CPU core each (`cpus: 0.5`, NW-12, D-065).
- postgres_exporter runs in R3's namespace and reads the lab database (10.0.6.10) over L6; Prometheus scrapes it at `pathlens-r3:9187` (D-037).
- `client-load` sends about 5 `POST /checkout` per second from `client` to checkout (D-028, D-038). `docker compose stop client-load` stops it; `LOAD_INTERVAL_S` in `.env` changes the rate (0.2 s = 5 per second).

## Another network

`bash lab/network.sh up <topology file>` runs the network of any topology file in place of the lab (D-092). `examples/shop.yaml` is one that has nothing in common with v6.

- `scripts/network_files.py` writes the files into `lab/generated/` (ignored by git): Compose, Prometheus, blackbox and dnsmasq. Images, commands, limits and scrape times are copied from the files of the lab, so a change here also reaches the other networks. It runs in a container, so the host needs no Python.
- A router becomes three small containers (node, node_exporter, blackbox_exporter), a host one: `docker exec -it pathlens-node.<name> bash` opens a shell in it. The example takes about 38 containers and 1.2 GB with the platform.
- The roles come from `monitoring`: the demo checkout app plays `service`, the load and the uptime probe run on `client`, PostgreSQL on `database`, dnsmasq on `dns`. Without `database`, PostgreSQL runs beside the service. Without `monitoring`, only the links are measured, and no incident opens.
- The routes are the ways that PathLens shows (`topology_path`): the shortest, and of several the one whose link IDs come first.
- The IPs of the file exist only inside the containers, so any range works, also the one of your own Wi-Fi.
- `break` cuts a link, `break <link> slow` adds 200 ms, `break <link> lossy` loses 5 % of the packets, `repair` ends all three. `slow` and `lossy` need the kernel module `sch_netem`.
- A port name can have at most 15 characters, the limit of Linux.
- Only for the normal lab: `lab-check.sh`, the fault runner with its catalogue, and the Grafana dashboard.

## Checks

- **`bash lab/lab-check.sh`** (NW-6), on the running lab: containers, interface names and IPs, tbf on both ends of every link, the traceroute path between every pair of hosts (expected hops worked out from `topology.yaml`), and iperf3 in both directions of every link (85 % to 105 % of `capacity_mbps`). Prints PASS or FAIL per check and `LAB OK` at the end. `--quick` skips iperf3. Works in Git Bash on Windows.
- `python3 -m unittest discover -s scripts/tests`: `compose.yaml` interfaces, IPs, subnets and shaping rates against `topology.yaml`.
- CI workflow "Lab runs" (NW-9, D-038): a congestion run (iperf3 on L2) and a netem fault run (10 % loss on L3) with the demo load; Grafana screenshots and the ground truth (`runs.json`) are in the run's artifact `lab-runs`.
- CI job "Lab network": runs `lab-check.sh`, starts the nodes, pings every host pair, checks both paths with traceroute, the tbf rates, iperf3 on L2 and L3, the qdisc metric, checkout's spans in Tempo, and the L2, L3, L6 counters under requests from `client`.
