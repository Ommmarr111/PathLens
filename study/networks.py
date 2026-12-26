"""The networks of the study: draws them, writes them down, and answers questions about them.

    python3 study/networks.py tuning            the two generated tuning networks, and the fault lists of all four
    python3 study/networks.py test <number>     the 12 test networks of the first round and their fault lists
    python3 study/networks.py new <number>      the 12 test networks of the second round (study/ROUND-2.md)
    python3 study/networks.py trial <number>    12 networks of the second round's kind to try the tools on

Every network is study/networks/<name>/topology.yaml, in the format of lab/topology.yaml, and plan.json with its ten runs
(faults.py). drawn.json holds the number of the test networks and the frozen commit that drew them, drawn-new.json that of the
second round. The same number always gives the same networks. The number of a round does not exist before its freeze: it is the
number that GitHub gives to the first check run of the frozen version (study/README.md).
"""
import collections
import itertools
import json
import pathlib
import random
import subprocess
import sys

import yaml

ROOT = pathlib.Path(__file__).resolve().parents[1]
FOLDER = ROOT / "study/networks"
HOSTS = ("client", "checkout", "database", "dns")
# The traffic of the service: who talks to whom.
TRAFFIC = {"client to checkout": ("client", "checkout"), "checkout to database": ("checkout", "database"), "checkout to dns": ("checkout", "dns")}
KINDS = ("tree", "ring", "campus", "mesh")
SIZES = range(4, 9)             # routers
NEW_SIZES = {"mesh": range(5, 9)}   # second round: a mesh of 4 routers has only one shape, and the first round used it
MOST_LINKS = 4                  # links to other routers on one router; the two cores of a campus may have more
TUNING_NUMBER = 1
TUNING = ("ring", "campus")     # v6 is a tree and the pilot network is a mesh
PER_KIND = 3


def ways(neighbours, start):
    """Distance from start, and the number of shortest ways, for every router."""
    distance, count, queue = {start: 0}, {start: 1}, collections.deque([start])
    while queue:
        here = queue.popleft()
        for there in neighbours[here]:
            if there not in distance:
                distance[there], count[there] = distance[here] + 1, 0
                queue.append(there)
            if distance[there] == distance[here] + 1:
                count[there] += count[here]
    return distance, count


# ---------------------------------------------------------------- drawing

def shape(kind, routers, rng):
    """The links between the routers, as a set of pairs."""
    order = list(routers)
    rng.shuffle(order)

    def branches(first):
        """Every router from `first` on hangs on one that is already there."""
        return {frozenset((order[i], rng.choice(order[:i]))) for i in range(first, len(order))}

    if kind == "tree":
        return branches(1)
    if kind == "ring":          # one loop of 3 or more routers, the others hang on it
        size = rng.randint(3, len(order))
        return {frozenset((order[i], order[(i + 1) % size])) for i in range(size)} | branches(size)
    if kind == "campus":        # two cores with a link between them; every other router has a link to one core or to both
        cores = order[:2]
        uplinks = {r: rng.choice(([cores[0]], [cores[1]], cores)) for r in order[2:]}
        if all(len(up) == 1 for up in uplinks.values()):
            return None         # that would be a tree
        return {frozenset(cores)} | {frozenset((r, core)) for r, up in uplinks.items() for core in up}
    tree = branches(1)          # a mesh: a tree with 2 to 4 more links, so at least two loops
    rest = [frozenset(pair) for pair in itertools.combinations(sorted(routers), 2) if frozenset(pair) not in tree]
    return tree | set(rng.sample(rest, min(rng.randint(2, 4), len(rest))))


def draw(kind, size, rng):
    """(links between routers, {host: router}): drawn again until exactly one shortest way joins every two hosts."""
    routers = [chr(ord("A") + i) for i in range(size)]
    while True:
        edges = shape(kind, routers, rng)
        place = dict(zip(HOSTS, rng.sample(routers, len(HOSTS))))
        if edges is None:
            continue
        neighbours = {r: sorted(n for e in edges if r in e for n in e - {r}) for r in routers}
        if kind != "campus" and max(map(len, neighbours.values())) > MOST_LINKS:
            continue
        if all(ways(neighbours, place[a])[1][place[b]] == 1 for a, b in itertools.combinations(HOSTS, 2)):
            return edges, place


def topology_of(edges, place, rng):
    """topology.yaml as a document. Link numbers, port order, which end comes first and speeds are drawn too."""
    routers = sorted({r for e in edges for r in e})
    pairs = sorted(tuple(sorted(e)) for e in edges) + [(place[h], h) for h in HOSTS]
    rng.shuffle(pairs)
    nodes = {n: {"id": n, "type": "router" if n in routers else "host"} for n in (*routers, *HOSTS)}
    for node in nodes.values():
        if node["id"] in ("checkout", "database"):
            node["services"] = [node["id"]]
        node["aliases"] = [node["id"]] + ([node["id"].lower()] if node["id"] in routers else ["dnsmasq"] if node["id"] == "dns" else [])
        node["interfaces"] = []
    links = []
    for number, pair in enumerate(pairs, 21):
        between_routers = pair[1] in routers
        if between_routers and rng.random() < 0.5:
            pair = pair[::-1]
        ends = []
        for i, name in enumerate(pair):
            port = {"id": f"{name}:eth{len(nodes[name]['interfaces'])}",
                    "ip": f"10.40.{number}.{i + 1 if name in routers else 10}", "link": f"L{number}"}
            nodes[name]["interfaces"].append(port)
            nodes[name]["aliases"].append(port["ip"])
            ends.append(port["id"])
        links.append({"id": f"L{number}", "a": ends[0], "b": ends[1],
                      "capacity_mbps": rng.choice((10, 20)) if between_routers else 100, "subnet": f"10.40.{number}.0/24"})
    return {"version": 1, "nodes": list(nodes.values()), "links": links}


def as_yaml(topology, title):
    """In the one-line style of v6, which lab-check.sh reads."""
    out = [f"# {title}", "", "version: 1", "", "nodes:"]
    for n in topology["nodes"]:
        out += [f"  - id: {n['id']}", f"    type: {n['type']}"]
        out += [f"    services: [{', '.join(n['services'])}]"] if "services" in n else []
        out += [f"    aliases: [{', '.join(n['aliases'])}]", "    interfaces:"]
        out += [f"      - {{id: \"{i['id']}\", ip: {i['ip']}, link: {i['link']}}}" for i in n["interfaces"]] + [""]
    out += ["links:"]
    out += [f"  - {{id: {k['id']}, a: \"{k['a']}\", b: \"{k['b']}\", capacity_mbps: {k['capacity_mbps']}, subnet: {k['subnet']}}}"
            for k in topology["links"]]
    return "\n".join(out) + "\n"


# ---------------------------------------------------------------- questions

class Network:
    """A topology.yaml with the answers that the lab files, the fault list and the scores need."""

    def __init__(self, name, topology):
        self.name, self.topology = name, topology
        self.links = {k["id"]: k for k in topology["links"]}
        self.ports = {i["id"]: i for n in topology["nodes"] for i in n["interfaces"]}
        self.of_node = {n["id"]: n["interfaces"] for n in topology["nodes"]}
        self.routers = [n["id"] for n in topology["nodes"] if n["type"] == "router"]
        self.ip = {h: self.of_node[h][0]["ip"] for h in HOSTS}
        nodes_of = {k: tuple(end.split(":")[0] for end in self.ends(k)) for k in self.links}
        self.by_pair = {frozenset(pair): k for k, pair in nodes_of.items()}
        self.neighbours = {r: sorted(o for a, b in nodes_of.values() for m, o in ((a, b), (b, a)) if m == r and o in self.routers)
                           for r in self.routers}
        self.place = {h: next(o for pair in nodes_of.values() if h in pair for o in pair if o != h) for h in HOSTS}

    @classmethod
    def load(cls, name):
        return cls(name, yaml.safe_load((FOLDER / name / "topology.yaml").read_text(encoding="utf-8")))

    def ends(self, link):
        return self.links[link]["a"], self.links[link]["b"]

    def far(self, port):
        a, b = self.ends(self.ports[port]["link"])
        return b if port == a else a

    def routers_between(self, start, end):
        """The routers of the shortest way between two routers. Between two hosts there is only one such way."""
        distance, _ = ways(self.neighbours, end)
        nodes = [start]
        while nodes[-1] != end:
            nodes.append(min(n for n in self.neighbours[nodes[-1]] if distance[n] == distance[nodes[-1]] - 1))
        return nodes

    def way(self, a, b):
        """The links from host a to host b, in order."""
        nodes = [a, *self.routers_between(self.place[a], self.place[b]), b]
        return [self.by_pair[frozenset(pair)] for pair in zip(nodes, nodes[1:])]

    def in_order(self, links):
        return sorted(links, key=lambda k: int(k[1:]))

    def service_links(self):
        """Every link that traffic of the service crosses: the two calls and the DNS lookups."""
        return self.in_order({k for pair in TRAFFIC.values() for k in self.way(*pair)})

    def dns_only_links(self):
        calls = {*self.way("client", "checkout"), *self.way("checkout", "database")}
        return self.in_order(set(self.way("checkout", "dns")) - calls)

    def extra_hosts(self):
        """The value of PathLens's setting Evidence:ExtraHosts, by one rule for every network.

        PathLens takes the links of the two calls, and every link of the nodes named here: the dns host, and the routers
        between checkout and dns that no call crosses. When a link that only DNS uses joins two routers of the calls, the
        first of the two is named as well.
        """
        calls = {r for a, b in (("client", "checkout"), ("checkout", "database")) for r in self.routers_between(self.place[a], self.place[b])}
        to_dns = self.routers_between(self.place["checkout"], self.place["dns"])
        extra = ["dns", *(r for r in to_dns if r not in calls)]
        for pair in zip(to_dns, to_dns[1:]):
            if self.by_pair[frozenset(pair)] in self.dns_only_links() and not set(pair) & set(extra):
                extra.append(pair[0])
        return extra

    def evidence_links(self):
        """The links that the evidence must hold with that setting. No link of the service may be missing."""
        extra = set(self.extra_hosts())
        links = {*self.way("client", "checkout"), *self.way("checkout", "database")}
        links |= {k for k in self.links if extra & {end.split(":")[0] for end in self.ends(k)}}
        missing = set(self.service_links()) - links
        if missing:
            raise SystemExit(f"{self.name}: the evidence would miss {sorted(missing)}")
        return self.in_order(links)


def same_shape(a, b):
    """Are two networks one drawing with other names? Same links between routers, and the four hosts at the same places."""
    if len(a.routers) != len(b.routers) or len(a.links) != len(b.links):
        return False

    def fits(name):
        done = len(name)
        if done == len(a.routers):
            return True
        r = a.routers[done]
        hosts = {h for h in HOSTS if a.place[h] == r}
        return any(fits({**name, r: s}) for s in b.routers if s not in name.values() and hosts == {h for h in HOSTS if b.place[h] == s}
                   and len(a.neighbours[r]) == len(b.neighbours[s])
                   and all((o in a.neighbours[r]) == (t in b.neighbours[s]) for o, t in name.items()))
    return fits({})


def write(name, kind, size, number, used=()):
    """Draws one network. A shape that is in `used` is drawn again: a rule of the second round, where new means new."""
    rng = random.Random(f"{number} {name}")
    while True:
        topology = topology_of(*draw(kind, size, rng), rng)
        if not any(same_shape(Network(name, topology), other) for other in used):
            break
    (FOLDER / name).mkdir(parents=True, exist_ok=True)
    title = f"{name}: a {kind} of {size} routers, drawn by study/networks.py from the number {number}. The rules are those of lab/topology.yaml."
    (FOLDER / name / "topology.yaml").write_text(as_yaml(topology, title), encoding="utf-8")
    return Network(name, topology)


def main(argv):
    if argv[1:] == ["tuning"]:
        number = TUNING_NUMBER
        for kind in TUNING:
            write(f"tuning-{kind}", kind, random.Random(f"{number} {kind}").choice(SIZES), number)
        names = ["v6", "pilot", *(f"tuning-{kind}" for kind in TUNING)]
    elif len(argv) == 3 and argv[1] in ("test", "new", "trial") and argv[2].isdigit():
        number, names = argv[2], []
        used = [Network.load(d.name) for d in sorted(FOLDER.iterdir()) if d.is_dir() and not d.name.startswith("new-")] if argv[1] == "new" else []
        for kind in KINDS:
            for i, size in enumerate(sorted(random.Random(f"{number} {kind}").sample(NEW_SIZES.get(kind, SIZES) if argv[1] == "new" else SIZES, PER_KIND)), 1):
                names.append(f"{argv[1]}-{kind}-{i}")
                network = write(names[-1], kind, size, number, used)
                if argv[1] == "new":
                    used.append(network)
    else:
        sys.exit(__doc__)
    import faults
    for name, on_hosts in zip(names, faults.deal(len(names), random.Random(f"{number} hosts"))):
        network = Network.load(name)
        plan = faults.write_plan(network, on_hosts, random.Random(f"{number} faults {name}"), slow_dns_program=argv[1] in ("new", "trial"))
        print(f"{name}: {len(network.routers)} routers, {len(network.links)} links, {len(network.service_links())} of them in use, "
              f"{len(network.dns_only_links())} only for DNS, {len(network.evidence_links())} in the evidence with ExtraHosts={','.join(network.extra_hosts())}\n"
              + "\n".join(f"  {r['group']:12} {r['scenario']['scenario_id']}" for r in plan))
    if argv[1] in ("test", "new"):
        frozen = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True, check=True).stdout.strip()
        (FOLDER / {"test": "drawn.json", "new": "drawn-new.json"}[argv[1]]).write_text(json.dumps({"number": number, "frozen_commit": frozen}, indent=1) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv)
