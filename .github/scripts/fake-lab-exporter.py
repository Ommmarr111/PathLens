"""Stand-in for the lab's exporters in CI (DO-8a check): serves the series that Metrics.md R2 and R3
name, with their labels, for every router interface and hop probe in lab/topology.yaml. Counters
grow at a fixed rate, so rate() gives known values. Not used outside CI.

Usage: python3 -I fake-lab-exporter.py <port>   (from the repository root; needs PyYAML)
"""
import http.server
import pathlib
import sys
import time

import yaml

sys.path.insert(0, str(pathlib.Path("scripts").resolve()))
import grafana_dashboard  # noqa: E402

TOPOLOGY = yaml.safe_load(pathlib.Path("lab/topology.yaml").read_text())
INTERFACES = [(node, i["id"].split(":", 1)[1]) for node, i in grafana_dashboard.router_interfaces(TOPOLOGY)]
PROBES = [(src, src_if, dst) for _, src, src_if, dst in grafana_dashboard.probes(TOPOLOGY)]
START = time.time()


def body():
    t = time.time() - START
    lines = []
    for metric, per_s in (("node_network_transmit_bytes_total", 500_000), ("node_network_receive_bytes_total", 250_000)):
        lines.append(f"# TYPE {metric} counter")
        lines += [f'{metric}{{node="{n}",device="{d}"}} {int(t * per_s)}' for n, d in INTERFACES]
    lines.append("# TYPE node_qdisc_drops_total counter")
    lines += [f'node_qdisc_drops_total{{node="{n}",device="{d}",kind="tbf"}} {int(t * 2)}' for n, d in INTERFACES]
    lines.append("# TYPE probe_success gauge")
    # One probe in ten fails, so the loss panel shows something.
    lines += [f'probe_success{{src="{s}",src_if="{si}",dst="{d}"}} {0 if int(t) % 10 == 0 else 1}' for s, si, d in PROBES]
    lines.append("# TYPE probe_icmp_duration_seconds gauge")
    for phase, value in (("resolve", 0.00001), ("setup", 0.00002), ("rtt", 0.0012)):
        lines += [f'probe_icmp_duration_seconds{{src="{s}",src_if="{si}",dst="{d}",phase="{phase}"}} {value}'
                  for s, si, d in PROBES]
    return ("\n".join(lines) + "\n").encode()


class Handler(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        data = body()
        self.send_response(200)
        self.send_header("Content-Type", "text/plain; version=0.0.4")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, *args):
        pass


http.server.ThreadingHTTPServer(("0.0.0.0", int(sys.argv[1])), Handler).serve_forever()
