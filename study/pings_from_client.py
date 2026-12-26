"""Could a few pings from the client settle the cause?  python3 study/pings_from_client.py

A calculation on the 12 test networks of the first round, with the lab's own static routes. No lab runs, and every ping is taken
to tell the truth: it is bad when the broken link is on its way or on the way back. It answers two questions for the plan of
the next phase: which causes can pings from the client tell apart at all, and how many pings are needed when each one is
chosen from the results so far.
"""
import statistics

import lab
from networks import FOLDER, Network

NO_LINK = "no link"         # the cause is a host or a program, so every ping is fine


def subnet(ip):
    return ip.rsplit(".", 1)[0] + ".0/24"


def crossed(net, routes, node, ip):
    """The links between a node and an address, along the routes of the lab."""
    owner = {port["ip"]: port["id"].split(":")[0] for port in net.ports.values()}
    links = set()
    while node != owner[ip]:
        beside = any(subnet(port["ip"]) == subnet(ip) for port in net.of_node[node])
        hop = ip if beside else next(via for to, via in routes[node] if to in (subnet(ip), "default"))
        links.add(next(port["link"] for port in net.of_node[node] if subnet(port["ip"]) == subnet(hop)))
        node = owner[hop]
    return links


def pings(net, source="client"):
    """{address: the links that its ping crosses, there and back}"""
    routes = lab.routes(net)
    return {port["ip"]: crossed(net, routes, source, port["ip"]) | crossed(net, routes, port["id"].split(":")[0], net.ip[source])
            for port in net.ports.values() if port["id"].split(":")[0] != source}


def needed(checks, suspects, cause):
    """Always takes the ping that leaves the fewest suspects in the worse case. Returns the number of pings and who is left."""
    count = 0
    while True:
        def worse(ip):
            bad = sum(s in checks[ip] for s in suspects)
            return max(bad, len(suspects) - bad)
        best = min(checks, key=lambda ip: (worse(ip), ip))
        if worse(best) == len(suspects):
            return count, suspects
        suspects = [s for s in suspects if (s in checks[best]) == (cause in checks[best])]
        count += 1


def main():
    counts, alone, possible = [], 0, []
    for folder in sorted(FOLDER.glob("test-*")):
        net = Network.load(folder.name)
        checks, suspects = pings(net), [*net.service_links(), NO_LINK]
        possible.append(len(checks))
        for cause in suspects:
            count, left = needed(checks, suspects, cause)
            counts.append(count)
            alone += left == [cause]
    print(f"{len(possible)} networks, {len(counts)} suspects, {alone} of them can be told apart by pings from the client")
    print(f"pings needed: {statistics.mean(counts):.1f} on average, {max(counts)} at most; possible: {min(possible)} to {max(possible)} in a network")


if __name__ == "__main__":
    main()
