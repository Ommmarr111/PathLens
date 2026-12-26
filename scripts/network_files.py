"""Turns a topology file into a lab that runs: a container for every node, the links between them with their speed, the
routes, and the Prometheus configuration that measures it all (D-092).

lab/network.sh runs this in a container and starts the result. By hand, from the repository root:

    python3 scripts/network_files.py < my-network.yaml | tar -x -C <folder>

Everything that is not about the network (images, commands, limits, scrape times, load) is copied from the files of the
lab, so there is one place to change it. The roles come from the file's `monitoring` section: the demo service (the checkout
app) runs on the node of `service`, the load and the uptime probe on `client`, PostgreSQL on `database`, dnsmasq on `dns`.
Without `database`, PostgreSQL runs beside the service on its node; without `dns`, the service uses the database's IP.
Without the section, only the links are measured.

Needs PyYAML.
"""
import copy
import io
import ipaddress
import pathlib
import re
import sys
import tarfile

import yaml

import platform_seed
from platform_seed import TopologyError

LAB = pathlib.Path(__file__).resolve().parents[1] / "lab"
NODE_ID = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]{0,62}")    # also a container name and a host name
PORT = re.compile(r"[A-Za-z0-9._-]{1,15}")                  # Linux allows 15 characters
LINK_ID = re.compile(r"L[0-9]{1,9}")
SERVICE = re.compile(r"[A-Za-z0-9][A-Za-z0-9._ -]{0,62}")
CONTAINER = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]+")
# Docker wants a range for every link. This one is kept for tests of network devices (RFC 2544), so no real network has it.
DOCKER_RANGE = ipaddress.ip_network("198.18.0.0/15")
MANAGEMENT_PORT = "pathlens0"
DATABASE_PORT = 5432


def read(text):
    """The file as a document. Every value stays text (a node may be called 1), only the speed is a number."""
    document = yaml.load(text, Loader=yaml.BaseLoader)
    if not isinstance(document, dict):
        raise TopologyError("the file is not a topology: it has no nodes and links")
    for link in document.get("links") or []:
        if str(link.get("capacity_mbps")).isdigit():
            link["capacity_mbps"] = int(link["capacity_mbps"])
        if link.get("subnet") in ("", "~", "null"):
            del link["subnet"]
    section = document.get("monitoring") or None
    document["monitoring"] = section and {k: None if v in ("", "~", "null") else v for k, v in section.items()}
    return document


class Network:
    def __init__(self, topology):
        self.nodes, self.ports, self.links = platform_seed.check(topology)
        self.routers = [n for n, node in self.nodes.items() if node["type"] == "router"]
        self.ports_of = {n: [p for p in self.ports.values() if p["node"] == n] for n in self.nodes}
        # (link, neighbour) in the order of the link IDs as text, like topology_path.
        self.neighbours = {n: sorted((p["link"], self.far(p)["node"]) for p in ports) for n, ports in self.ports_of.items()}
        monitoring = topology["monitoring"] or {}
        self.service = monitoring.get("service")
        self.host = next((n for n, node in self.nodes.items() if self.service in (node.get("services") or [])), None)
        self.client, self.database, self.dns = (monitoring.get(k) for k in ("client", "database", "dns"))
        self.check_names()

    def check_names(self):
        """What a real container cannot do, on top of the rules of platform_seed.check."""
        errors = [f"node {n!r}: to run it, the id must start with a letter or digit and have at most 63 characters"
                  for n in self.nodes if not NODE_ID.fullmatch(n)]
        errors += [f"port {p['id']!r}: to run it, the port name can have at most 15 letters, digits, dots, dashes and underscores"
                   for p in self.ports.values() if not PORT.fullmatch(p["ifname"]) or p["ifname"] in ("lo", ".", "..", MANAGEMENT_PORT)]
        for port in self.ports.values():
            try:
                ipaddress.IPv4Address(port["ip"])
            except ValueError:
                errors.append(f"port {port['id']!r}: {port['ip']!r} is not an IPv4 address")
        errors += [f"link {k!r}: the id must be L and a number, like L12" for k in self.links if not LINK_ID.fullmatch(k)]
        if self.service and not SERVICE.fullmatch(self.service):
            errors.append(f"service {self.service!r}: the name can have letters, digits, spaces, dots, dashes and underscores")
        lower = [n.lower() for n in self.nodes]
        errors += [f"node {n!r}: another node has the same id in other letters (a and A)"
                   for n in self.nodes if lower.count(n.lower()) > 1]
        errors += [f"node {self.nodes[n]['id']!r}: it has a role in `monitoring`, so it needs a port"
                   for n in self.roles() if not self.ports_of[n]]
        if errors:
            raise TopologyError("\n".join(errors))

    def roles(self):
        return [n for n in (self.host, self.client, self.database, self.dns) if n]

    def far(self, port):
        """The port at the other end of the link."""
        link = self.links[port["link"]]
        return self.ports[link["b"] if link["a"] == port["id"] else link["a"]]

    def ip(self, node):
        return self.ports_of[node][0]["ip"]

    def beside(self, node):
        """The router next to a host. It is on the management network, and its way to the host is one link."""
        return node if node in self.routers else self.far(self.ports_of[node][0])["node"]

    # -------------------------------------------------------------- routes

    def ways_to(self, goal):
        """{node: link to take} towards `goal`, as topology_path walks: the shortest way, only routers pass traffic on, and
        of several shortest ways the link whose ID comes first as text."""
        distance, queue, ways = {goal: 0}, [goal], {}
        for here in queue:
            if here != goal and here not in self.routers:
                continue
            for _, there in self.neighbours[here]:
                if there not in distance:
                    distance[there] = distance[here] + 1
                    queue.append(there)
        for node in queue[1:]:
            ways[node] = next(link for link, there in self.neighbours[node]
                              if distance.get(there) == distance[node] - 1 and (there == goal or there in self.routers))
        return ways

    def walk(self, ways, start):
        """[(node, link, next node)] from `start` to the end of `ways`; empty when there is no way."""
        steps, here = [], start
        while here in ways:
            there = next(n for link, n in self.neighbours[here] if link == ways[here])
            steps.append((here, ways[here], there))
            here = there
        return steps

    def calls(self):
        """The watched calls: client to service, service to database, service to DNS server."""
        calls = ((self.client, self.host), (self.host, self.database), (self.host, self.dns))
        return [(start, goal) for start, goal in calls if start and goal]

    def watched(self):
        """The links that the watched calls cross."""
        return {link for start, goal in self.calls() for _, link, _ in self.walk(self.ways_to(goal), start)}

    def all_ways(self):
        """{goal: {node: link to take}}. The answers of the watched calls come back over the links of the question, where the
        file has several ways of the same length: PathLens shows and checks the way of the question only."""
        ways = {goal: self.ways_to(goal) for goal in self.nodes}
        steps = {(start, goal): self.walk(ways[goal], start) for start, goal in self.calls()}
        fixed = {(goal, here) for (_, goal), walked in steps.items() for here, _, _ in walked}
        for (start, _), walked in steps.items():
            for _, link, there in walked:
                if (start, there) not in fixed:
                    fixed.add((start, there))
                    ways[start][there] = link
        return ways

    def routes(self):
        """{node: [(IP, next hop)]} for every IP that is not at the other end of one of the node's own links."""
        ways, table = self.all_ways(), {n: [] for n in self.nodes}
        port_at = {(p["node"], p["link"]): p for p in self.ports.values()}
        for port in self.ports.values():
            for node, link in ways[port["node"]].items():
                if self.far(port)["node"] != node:
                    table[node].append((port["ip"], self.far(port_at[node, link])["ip"]))
        return table

    # -------------------------------------------------------------- probes

    def pings(self):
        """(from port, to port): over every link from its a end, and back when the b end is a router too, as in the lab."""
        pairs = [(self.ports[k["a"]], self.ports[k["b"]]) for k in self.links.values()]
        return pairs + [(b, a) for a, b in pairs if b["node"] in self.routers]


def service_of(kind, node):
    """Compose service of a node: the dot keeps it apart from the services of the platform."""
    return f"{kind}.{node.lower()}"


def app_container(node):
    """cAdvisor names a container; PathLens takes its CPU for the node that has the name as an alias."""
    names = [node["id"], *platform_seed.aliases_of(node)]
    return next(str(name) for name in names if CONTAINER.fullmatch(str(name)))


def compose(net, lab):
    old, services = lab["services"], {}

    def put(name, template, **changes):
        services[name] = {**copy.deepcopy(old[template]), "container_name": f"pathlens-{name}", **changes}
        return services[name]

    routes = net.routes()
    on_management = {*net.routers, net.client, net.host}
    for node, ports in net.ports_of.items():
        networks = {p["link"]: {"interface_name": p["ifname"]} for p in ports}
        if node in on_management:
            networks["management"] = {"interface_name": MANAGEMENT_PORT}
        made = put(service_of("node", node), "R1" if node in net.routers else "client", hostname=node, networks=networks, environment={
            "TBF": " ".join(f"{p['ifname']}:{net.links[p['link']]['capacity_mbps']}" for p in ports),
            "LINKS": " ".join(f"{p['ifname']}/{p['ip']}/{net.far(p)['ip']}" for p in ports),
            "ROUTES": " ".join(f"{ip}/{hop}" for ip, hop in routes[node])})
        made["volumes"] = [v.replace("./lab/apply-routes.sh", "./lab/apply-network.sh") for v in made["volumes"]]
        if net.dns and node == net.host:
            # Docker's own resolver answers the names it knows (otel-collector) and asks this one for the rest.
            made["dns"] = [net.ip(net.dns)]
        if not networks:
            made["network_mode"] = "none"
            del made["networks"]
        own = f"service:{service_of('node', node)}"
        if node in net.routers:
            put(service_of("node-exporter", node), "node-exporter-r1", network_mode=own)
        if node in net.routers or node == net.client:
            put(service_of("blackbox", node), "blackbox-r1", network_mode=own, volumes=["./lab/generated/blackbox.yml:/etc/blackbox/blackbox.yml:ro"])

    for name in ("prometheus", "cadvisor"):
        services[name] = copy.deepcopy(old[name])
    services["prometheus"]["volumes"] = ["./lab/generated/prometheus.yml:/etc/prometheus/prometheus.yml:ro"]
    # The lab's own rule names the lab's addresses. This one takes the bridges below, whatever the addresses are.
    rule = "DOCKER-USER {} -i plab+ -o plab+ -j ACCEPT"
    services["lab-firewall"] = {**copy.deepcopy(old["lab-firewall"]), "volumes": [], "command": [
        "sh", "-c", f"iptables -C {rule.format('')} 2>/dev/null || iptables -I {rule.format('1')}"]}
    if net.service:
        services |= apps(net, old)

    ranges = DOCKER_RANGE.subnets(new_prefix=29)
    networks = {k: {"name": f"network_{k}", "internal": True, "driver_opts": {"com.docker.network.bridge.name": f"plab{i}"},
                    "ipam": {"config": [{"subnet": str(next(ranges))}]}} for i, k in enumerate(net.links, 1)}
    return {"services": services, "networks": networks}


def apps(net, old):
    """The demo service, its database, its DNS server and its load, each in the network of its node."""
    healthy = {"condition": "service_healthy"}
    made = {name: copy.deepcopy(old[name]) for name in ("checkout-app", "database-app", "client-load")}
    app, database, load = made.values()
    host, client = service_of("node", net.host), service_of("node", net.client)

    app.update(container_name=app_container(net.nodes[net.host]), network_mode=f"service:{host}")
    app["depends_on"] = {host: healthy, "database-app": healthy, "otel-collector": {"condition": "service_started"}}
    app["environment"]["OTEL_SERVICE_NAME"] = net.service
    at = "127.0.0.1" if not net.database else net.database if net.dns else net.ip(net.database)
    app["environment"]["ConnectionStrings__Demo"] = app["environment"]["ConnectionStrings__Demo"].replace("Host=database;", f"Host={at};")

    place = service_of("node", net.database or net.host)
    database.update(network_mode=f"service:{place}",
                    container_name=app_container(net.nodes[net.database]) if net.database else "pathlens-demo-database")
    database["depends_on"] = {place: healthy, "database-log-init": database["depends_on"]["database-log-init"]}

    load["network_mode"] = f"service:{client}"
    load["depends_on"] = {client: healthy, "checkout-app": healthy}
    load["command"] = [re.sub(r"http://[0-9.]+:", f"http://{net.ip(net.host)}:", part) for part in load["command"]]

    if net.database:
        exporter = made["postgres-exporter"] = copy.deepcopy(old["postgres-exporter"])
        beside = service_of("node", net.beside(net.database))
        exporter["network_mode"] = f"service:{beside}"
        exporter["environment"]["DATA_SOURCE_URI"] = f"{net.ip(net.database)}:{DATABASE_PORT}/checkout?sslmode=disable"
        exporter["depends_on"] = {beside: healthy, "database-app": healthy}
    if net.dns:
        dns = made["dnsmasq"] = copy.deepcopy(old["dnsmasq"])
        dns.update(container_name=app_container(net.nodes[net.dns]), network_mode=f"service:{service_of('node', net.dns)}",
                   volumes=["./lab/generated/dnsmasq.conf:/etc/dnsmasq.conf:ro"], depends_on={service_of("node", net.dns): healthy})
        app["depends_on"]["dnsmasq"] = {"condition": "service_started"}
    return made


def prometheus(net, lab):
    """An exporter shares the network of its node, so it answers under the name of the node's service."""
    document = copy.deepcopy(lab)
    jobs = {j["job_name"]: j for j in document["scrape_configs"]}
    jobs["blackbox-icmp"]["static_configs"] = [
        {"targets": [there["ip"]], "labels": {"module": here["id"], "exporter": f"{service_of('node', here['node'])}:9115",
                                              "src": here["node"], "src_if": here["id"], "dst": there["node"]}}
        for here, there in net.pings()]
    for name in ("node-exporter-fast", "node-exporter-slow"):
        jobs[name]["static_configs"] = [{"targets": [f"{service_of('node', r)}:9100"], "labels": {"node": r}} for r in net.routers]

    def probe(job, target, source, goal):
        jobs[job]["static_configs"] = [{"targets": [target], "labels": {"src": source, "dst": goal}}]
        jobs[job]["relabel_configs"][-1]["replacement"] = f"{service_of('node', source)}:9115"

    unused = {"uptime_checkout", "dns_lookup", "postgres-exporter"}
    if net.service:
        unused.discard("uptime_checkout")
        probe("uptime_checkout", f"http://{net.ip(net.host)}:8080/products", net.client, net.service)
    if net.dns:
        unused.discard("dns_lookup")
        probe("dns_lookup", f"{net.ip(net.dns)}:53", net.beside(net.dns), net.dns)
    if net.database:
        unused.discard("postgres-exporter")
        jobs["postgres-exporter"]["static_configs"] = [
            {"targets": [f"{service_of('node', net.beside(net.database))}:9187"], "labels": {"node": net.database}}]
    document["scrape_configs"] = [j for j in document["scrape_configs"] if j["job_name"] not in unused]
    return document


def name_and_ip(net):
    """What the DNS probe asks for, as the service does: the database, or the service's own node without one."""
    node = net.database or net.host
    return node, net.ip(node)


def blackbox(net, lab):
    old, modules = lab["modules"], {}
    for here, _ in net.pings():
        modules[here["id"]] = copy.deepcopy(old["icmp_r1_eth0"])
        modules[here["id"]]["icmp"]["source_ip_address"] = here["ip"]
    if net.service:
        modules["http_uptime"] = old["http_uptime"]
    if net.dns:
        name, ip = name_and_ip(net)
        modules["dns_database"] = copy.deepcopy(old["dns_database"])
        modules["dns_database"]["dns"]["query_name"] = name
        modules["dns_database"]["dns"]["validate_answer_rrs"]["fail_if_none_matches_regexp"] = [".*\\t" + re.escape(ip) + "$"]
    return {"modules": modules}


def dnsmasq(net, lab):
    lines = [line for line in lab.splitlines() if not line.startswith(("#", "local=", "host-record="))]
    for node in filter(None, (net.database, net.host)):
        lines += [f"local=/{node}/", f"host-record={node},{net.ip(node)}"]
    return "\n".join(lines) + "\n"


def files(text, lab=LAB):
    """{name: text} of everything in lab/generated."""
    net = Network(read(text))
    note = "# Written by scripts/network_files.py from topology.yaml beside this file, and from the lab's own file. Do not edit.\n"

    def load(name):
        return yaml.safe_load((lab / name).read_text(encoding="utf-8"))

    def dump(document):
        return note + yaml.safe_dump(document, sort_keys=False, width=1000)

    made = {
        "topology.yaml": text,
        "compose.yaml": dump(compose(net, load("compose.yaml"))),
        "prometheus.yml": dump(prometheus(net, load("prometheus.yml"))),
        "blackbox.yml": dump(blackbox(net, load("blackbox.yml"))),
        # For lab/network.sh: link, a end, b end. The links of the watched calls first.
        "links.txt": "".join(f"{k} {net.links[k]['a']} {net.links[k]['b']}\n" for k in sorted(net.links, key=lambda k: k not in net.watched())),
    }
    if net.dns:
        made["dnsmasq.conf"] = note + dnsmasq(net, (lab / "dnsmasq.conf").read_text(encoding="utf-8"))
    return made


def main():
    try:
        made = files(sys.stdin.buffer.read().decode("utf-8-sig"))
    except (TopologyError, yaml.YAMLError, ValueError) as e:
        sys.exit(f"This file cannot be run:\n{e}")
    except (AttributeError, TypeError):
        sys.exit("This file cannot be run: it does not have the form of lab/topology.yaml.")
    with tarfile.open(fileobj=sys.stdout.buffer, mode="w|") as archive:
        for name, text in made.items():
            content = text.encode("utf-8")
            entry = tarfile.TarInfo(name)
            entry.size = len(content)
            archive.addfile(entry, io.BytesIO(content))


if __name__ == "__main__":
    main()
