"""Generate the platform database seed from lab/topology.yaml (Baseline §4.1, decisions.md D-021).

Checks the file first and stops on any of the Baseline §4.1 errors:
  - duplicate node, interface or link ID, duplicate IP or alias
  - interface ID not equal to node:ifname
  - IP outside its link subnet
  - interfaces[].link not matching links[].a/b
  - an interface used by two links
and also: unknown node type, a link `a` end that is not a router interface (Baseline §3),
capacity not above 0, an interface that is not an end of any link, a `monitoring` section that
names something the file does not have (D-091).

The seed is only the first topology of an empty database. The back-end loads any other file itself,
with the same checks: backend/src/PathLens.Domain/Topology/TopologyFileCheck.cs.

Usage (from the repository root):
  python3 scripts/platform_seed.py lab/topology.yaml > db/platform/002_seed.sql
Needs PyYAML.
"""
import argparse
import hashlib
import ipaddress
import pathlib
import sys

import yaml


class TopologyError(Exception):
    pass


def aliases_of(node):
    """The names under `aliases`, then the node's own id and IPs if they are not among them."""
    own = [node["id"], *(iface.get("ip") for iface in node.get("interfaces") or [])]
    return list(dict.fromkeys(str(a) for a in [*(node.get("aliases") or []), *own]))


def check_monitoring(monitoring, nodes):
    """The problems of the `monitoring` section: what PathLens watches in this network (D-091)."""
    if monitoring is None:
        return []
    service, client = monitoring.get("service"), monitoring.get("client")
    host = next((n for n, node in nodes.items() if service in (node.get("services") or [])), None)
    errors = []
    if host is None:
        errors.append(f"monitoring: service {service!r} is not under `services` of any node")
    named = {"client": client, "database": monitoring.get("database"), "dns": monitoring.get("dns")}
    for key, node_id in named.items():
        if (node_id is not None or key == "client") and node_id not in nodes:
            errors.append(f"monitoring: {key} {node_id!r} is not a node")
    used = [n for n in (host, *named.values()) if n is not None]
    if len(set(used)) != len(used):
        errors.append("monitoring: the service, client, database and dns must be on different nodes")
    return errors


def check(topology):
    """Return (nodes, interfaces, links) after checking every rule. Raises TopologyError."""
    errors = []
    nodes, interfaces, links = {}, {}, {}
    ips, aliases = {}, {}

    for node in topology.get("nodes") or []:
        node_id = node.get("id")
        if not node_id:
            errors.append("a node has no id")
            continue
        if node_id in nodes:
            errors.append(f"duplicate node id {node_id}")
        if node.get("type") not in ("router", "host"):
            errors.append(f"node {node_id}: type must be router or host, not {node.get('type')!r}")
        nodes[node_id] = node
        for alias in aliases_of(node):
            if alias in aliases:
                errors.append(f"duplicate alias {alias} ({aliases[alias]} and {node_id})")
            aliases[alias] = node_id
        for iface in node.get("interfaces") or []:
            iface_id = iface.get("id", "")
            node_part, _, ifname = iface_id.partition(":")
            if node_part != node_id or not ifname:
                errors.append(f"interface {iface_id!r} on node {node_id}: id must be {node_id}:<ifname>")
            if iface_id in interfaces:
                errors.append(f"duplicate interface id {iface_id}")
            ip = str(iface.get("ip"))
            if ip in ips:
                errors.append(f"duplicate IP {ip} ({ips[ip]} and {iface_id})")
            ips[ip] = iface_id
            interfaces[iface_id] = {"id": iface_id, "node": node_id, "ifname": ifname, "ip": ip, "link": iface.get("link")}

    used_by = {}
    for link in topology.get("links") or []:
        link_id = link.get("id")
        if not link_id:
            errors.append("a link has no id")
            continue
        if link_id in links:
            errors.append(f"duplicate link id {link_id}")
        links[link_id] = link
        if not isinstance(link.get("capacity_mbps"), int) or link["capacity_mbps"] <= 0:
            errors.append(f"link {link_id}: capacity_mbps must be an integer above 0")
        subnet = None
        if link.get("subnet") is not None:
            try:
                subnet = ipaddress.ip_network(str(link["subnet"]))
            except ValueError:
                errors.append(f"link {link_id}: subnet {link['subnet']!r} is not a network")
        if link.get("a") == link.get("b"):
            errors.append(f"link {link_id}: a and b are the same interface")
        for end in ("a", "b"):
            iface_id = link.get(end)
            iface = interfaces.get(iface_id)
            if iface is None:
                errors.append(f"link {link_id}: {end} end {iface_id!r} is not an interface")
                continue
            if iface_id in used_by:
                errors.append(f"interface {iface_id} is used by two links ({used_by[iface_id]} and {link_id})")
            used_by[iface_id] = link_id
            if iface["link"] != link_id:
                errors.append(f"interface {iface_id} says link {iface['link']}, but link {link_id} uses it")
            if subnet is not None and ipaddress.ip_address(iface["ip"]) not in subnet:
                errors.append(f"interface {iface_id}: IP {iface['ip']} is outside {link_id} subnet {subnet}")
        a_iface = interfaces.get(link.get("a"))
        if a_iface is not None and nodes[a_iface["node"]].get("type") != "router":
            errors.append(f"link {link_id}: the a end must be a router interface (Baseline §3)")

    for iface_id, iface in interfaces.items():
        if iface_id not in used_by:
            errors.append(f"interface {iface_id} is not an end of any link (it says {iface['link']!r})")

    errors += check_monitoring(topology.get("monitoring"), nodes)

    if errors:
        raise TopologyError("\n".join(errors))
    return nodes, interfaces, links


def sql(value):
    if value is None:
        return "NULL"
    return "'" + str(value).replace("'", "''") + "'"


def render(topology, source_hash):
    nodes, interfaces, links = check(topology)
    out = [
        "-- PathLens platform database: seed (Baseline §4.1, §6).",
        "-- GENERATED by scripts/platform_seed.py from lab/topology.yaml. Do not edit by hand:",
        "--   python3 scripts/platform_seed.py lab/topology.yaml > db/platform/002_seed.sql",
        "-- Runs once on an empty database, after 001_schema.sql. CI checks that this file is up to date.",
        "",
        "BEGIN;",
        "",
        "INSERT INTO node (id, type) VALUES",
        ",\n".join(f"    ({sql(n)}, {sql(node['type'])})" for n, node in nodes.items()) + ";",
        "",
        "INSERT INTO interface (id, node_id, ifname, ip) VALUES",
        ",\n".join(f"    ({sql(i['id'])}, {sql(i['node'])}, {sql(i['ifname'])}, {sql(i['ip'])})" for i in interfaces.values()) + ";",
        "",
        "INSERT INTO link (id, a_interface_id, b_interface_id, capacity_mbps, subnet) VALUES",
        ",\n".join(
            f"    ({sql(l['id'])}, {sql(l['a'])}, {sql(l['b'])}, {l['capacity_mbps']}, {sql(l.get('subnet'))})"
            for l in links.values()) + ";",
        "",
    ]
    services = [(str(s), n) for n, node in nodes.items() for s in node.get("services") or []]
    if services:
        out += ["INSERT INTO service (name, node_id) VALUES",
                ",\n".join(f"    ({sql(s)}, {sql(n)})" for s, n in services) + ";", ""]
    aliases = [(a, n) for n, node in nodes.items() for a in aliases_of(node)]
    out += [
        "INSERT INTO alias (alias, node_id) VALUES",
        ",\n".join(f"    ({sql(a)}, {sql(n)})" for a, n in aliases) + ";",
        "",
    ]
    monitoring = topology.get("monitoring")
    if monitoring:
        values = ", ".join(sql(monitoring.get(key)) for key in ("service", "client", "database", "dns"))
        out += ["INSERT INTO monitoring (service, client_node, database_node, dns_node) VALUES", f"    ({values});", ""]
    out += [
        "INSERT INTO topology_meta (version_label, source_hash) VALUES",
        f"    ({sql(topology.get('label'))}, {sql(source_hash)});",
        "",
        "-- The same checks as the generator, in the database (Baseline §4.1: the seed fails on any of them).",
        "DO $$",
        "BEGIN",
        "    IF EXISTS (SELECT 1 FROM link l JOIN interface i ON i.id IN (l.a_interface_id, l.b_interface_id)",
        "               WHERE l.subnet IS NOT NULL AND NOT (i.ip << l.subnet)) THEN",
        "        RAISE EXCEPTION 'An interface IP is outside its link subnet';",
        "    END IF;",
        "    IF EXISTS (SELECT 1 FROM link a JOIN link b ON a.id <> b.id",
        "               AND (a.a_interface_id IN (b.a_interface_id, b.b_interface_id)",
        "                    OR a.b_interface_id IN (b.a_interface_id, b.b_interface_id))) THEN",
        "        RAISE EXCEPTION 'An interface is used by two links';",
        "    END IF;",
        "    IF EXISTS (SELECT 1 FROM interface i WHERE NOT EXISTS",
        "               (SELECT 1 FROM link l WHERE i.id IN (l.a_interface_id, l.b_interface_id))) THEN",
        "        RAISE EXCEPTION 'An interface is not an end of any link';",
        "    END IF;",
        "    IF EXISTS (SELECT 1 FROM link l JOIN interface i ON i.id = l.a_interface_id",
        "               JOIN node n ON n.id = i.node_id WHERE n.type <> 'router') THEN",
        "        RAISE EXCEPTION 'The a end of a link is not a router interface';",
        "    END IF;",
        "END",
        "$$;",
        "",
        "COMMIT;",
        "",
    ]
    return "\n".join(out)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("topology", type=pathlib.Path)
    args = parser.parse_args()
    raw = args.topology.read_bytes()
    try:
        sys.stdout.write(render(yaml.safe_load(raw), "sha256:" + hashlib.sha256(raw).hexdigest()))
    except TopologyError as e:
        sys.exit(f"{args.topology} is not valid:\n{e}")


if __name__ == "__main__":
    main()
