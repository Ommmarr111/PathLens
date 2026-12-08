import json
import subprocess
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from urllib.parse import urlparse
import os

NODE = os.environ["NODE"]
DEVICES = os.environ["DEVICES"].split(",")
PORT = 9200

previous = {}
totals = {device: 0 for device in DEVICES}


def read_drops(device):
    result = subprocess.run(
        ["tc", "-j", "-s", "qdisc", "show", "dev", device],
        capture_output=True,
        text=True,
        check=True,
    )
    qdiscs = json.loads(result.stdout)
    return sum(int(q.get("drops", 0)) for q in qdiscs)


def metrics():
    lines = [
        "# HELP node_qdisc_drops_total Total packets dropped by the interface qdisc.",
        "# TYPE node_qdisc_drops_total counter",
    ]

    for device in DEVICES:
        try:
            current = read_drops(device)
            old = previous.get(device)

            if old is None:
                totals[device] += current
            elif current >= old:
                totals[device] += current - old
            else:
                # The qdisc counter was reset or the qdisc was replaced.
                totals[device] += current

            previous[device] = current
        except Exception as exc:
            print(f"Could not read {NODE}:{device}: {exc}", flush=True)

        lines.append(
            f'node_qdisc_drops_total{{node="{NODE}",device="{device}"}} '
            f'{totals[device]}'
        )

    return "\n".join(lines) + "\n"


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if urlparse(self.path).path != "/metrics":
            self.send_error(404)
            return

        body = metrics().encode()
        self.send_response(200)
        self.send_header("Content-Type", "text/plain; version=0.0.4")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def log_message(self, fmt, *args):
        print(fmt % args, flush=True)


print(f"Starting qdisc exporter for {NODE} on port {PORT}", flush=True)
HTTPServer(("0.0.0.0", PORT), Handler).serve_forever()
