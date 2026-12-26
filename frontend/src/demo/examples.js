// DEMO DATA (FE-7): the example responses from the API contract, copied as they are. The Phase 2
// endpoints are in demo/phase2.js.
// The contract says: "All example values are illustrative, not lab results."
// Served by demo/demoAdapter.js only in demo mode, with a "Demo mode" banner on every page.

import { DEMO_TOKEN } from './demo.js'

// GET /api/health
export const health = {
  status: 'degraded',
  time: '2026-12-10T14:00:00Z',
  components: {
    platform_db: 'ok',
    prometheus: 'ok',
    tempo: 'unavailable',
    server_time_source: { active: 'estimated', status: 'ok' },
  },
  topology: { version_label: 'v6', source_hash: 'sha256:…', loaded_at: '2026-12-10T13:58:00Z' },
}

// GET /api/links/metrics
export const linkMetrics = {
  time: '2026-12-10T14:00:00Z',
  rate_window_s: 5,
  loss_window_s: 30,
  links: [
    {
      link_id: 'L2',
      capacity_mbps: 10,
      measured_at: 'R1:eth0',
      directions: [
        { from_node: 'R1', to_node: 'R2', bps: 8400000, util_pct: 84.0, status: 'ok' },
        { from_node: 'R2', to_node: 'R1', bps: 1200000, util_pct: 12.0, status: 'ok' },
      ],
      util_pct_max: 84.0,
      probes: [
        { src_if: 'R1:eth0', dst: 'R2', loss_pct: 0.0, latency_ms: 0.42, status: 'ok' },
        { src_if: 'R2:eth0', dst: 'R1', loss_pct: null, latency_ms: null, status: 'stale' },
      ],
      qdisc_drops_per_s: null,
      qdisc_status: 'not_available',
    },
  ],
}

// POST /api/auth/login (200). In demo mode the user is the one who typed, role from the example.
// It lasts 2 days, not the example's hour, so a presentation is never interrupted by a sign-out.
export const loginResponse = {
  access_token: DEMO_TOKEN,
  token_type: 'bearer',
  expires_in_s: 2 * 24 * 3600,
  user: { username: 'demo', role: 'admin' },
}

// GET /api/topology
export const topology = {
  version_label: 'v6',
  monitoring: { service: 'checkout', service_node: 'checkout', client_node: 'client', database_node: 'database', dns_node: 'dns' },
  nodes: [
    {
      id: 'R1',
      type: 'router',
      services: [],
      interfaces: [
        { id: 'R1:eth0', ifname: 'eth0', ip: '10.0.2.1', link_id: 'L2' },
        { id: 'R1:eth1', ifname: 'eth1', ip: '10.0.3.1', link_id: 'L3' },
        { id: 'R1:eth2', ifname: 'eth2', ip: '10.0.4.1', link_id: 'L4' },
        { id: 'R1:eth3', ifname: 'eth3', ip: '10.0.7.1', link_id: 'L7' },
      ],
    },
    {
      id: 'R2',
      type: 'router',
      services: [],
      interfaces: [
        { id: 'R2:eth0', ifname: 'eth0', ip: '10.0.2.2', link_id: 'L2' },
        { id: 'R2:eth1', ifname: 'eth1', ip: '10.0.5.1', link_id: 'L5' },
      ],
    },
    {
      id: 'R3',
      type: 'router',
      services: [],
      interfaces: [
        { id: 'R3:eth0', ifname: 'eth0', ip: '10.0.3.2', link_id: 'L3' },
        { id: 'R3:eth1', ifname: 'eth1', ip: '10.0.6.1', link_id: 'L6' },
      ],
    },
    {
      id: 'checkout',
      type: 'host',
      services: ['checkout'],
      interfaces: [{ id: 'checkout:eth0', ifname: 'eth0', ip: '10.0.5.10', link_id: 'L5' }],
    },
    {
      id: 'database',
      type: 'host',
      services: ['database'],
      interfaces: [{ id: 'database:eth0', ifname: 'eth0', ip: '10.0.6.10', link_id: 'L6' }],
    },
    {
      id: 'client',
      type: 'host',
      services: [],
      interfaces: [{ id: 'client:eth0', ifname: 'eth0', ip: '10.0.7.10', link_id: 'L7' }],
    },
    {
      id: 'dns',
      type: 'host',
      services: [],
      interfaces: [{ id: 'dns:eth0', ifname: 'eth0', ip: '10.0.4.10', link_id: 'L4' }],
    },
  ],
  links: [
    { id: 'L2', a: 'R1:eth0', b: 'R2:eth0', capacity_mbps: 10, subnet: '10.0.2.0/24' },
    { id: 'L3', a: 'R1:eth1', b: 'R3:eth0', capacity_mbps: 10, subnet: '10.0.3.0/24' },
    { id: 'L4', a: 'R1:eth2', b: 'dns:eth0', capacity_mbps: 100, subnet: '10.0.4.0/24' },
    { id: 'L5', a: 'R2:eth1', b: 'checkout:eth0', capacity_mbps: 100, subnet: '10.0.5.0/24' },
    { id: 'L6', a: 'R3:eth1', b: 'database:eth0', capacity_mbps: 100, subnet: '10.0.6.0/24' },
    { id: 'L7', a: 'R1:eth3', b: 'client:eth0', capacity_mbps: 100, subnet: '10.0.7.0/24' },
  ],
}

// GET /api/topology/health, example "fault_on_L3". It lists only some links and nodes:
// the ones it leaves out are shown as unknown.
export const topologyHealth = {
  time: '2026-12-10T14:00:00Z',
  links: [
    { link_id: 'L2', status: 'ok', util_pct_max: 41.0, loss_pct_max: 0.0, reasons: [] },
    { link_id: 'L3', status: 'critical', util_pct_max: 12.0, loss_pct_max: 6.7, reasons: ['loss'] },
    { link_id: 'L4', status: 'unknown', util_pct_max: 0.3, loss_pct_max: null, reasons: ['no_probe_data'] },
  ],
  nodes: [
    { node_id: 'R3', status: 'reachable', reasons: [] },
    { node_id: 'dns', status: 'unknown', reasons: ['no_probe_data'] },
  ],
}

// GET /api/paths. The contract's example is checkout → database; client → checkout is from the
// example evidence bundle (contracts/ai/examples), and checkout → dns follows the same topology.
const hop = (hop_no, link_id, egress_interface, ingress_interface, capacity_mbps) => ({
  hop_no,
  link_id,
  from_node: egress_interface.split(':')[0],
  egress_interface,
  ingress_interface,
  to_node: ingress_interface.split(':')[0],
  capacity_mbps,
})
export const path = {
  from: 'checkout',
  to: 'database',
  links: ['L5', 'L2', 'L3', 'L6'],
  routers: ['R2', 'R1', 'R3'],
  hops: [
    { hop_no: 1, link_id: 'L5', from_node: 'checkout', egress_interface: 'checkout:eth0', ingress_interface: 'R2:eth1', to_node: 'R2', capacity_mbps: 100 },
    { hop_no: 2, link_id: 'L2', from_node: 'R2', egress_interface: 'R2:eth0', ingress_interface: 'R1:eth0', to_node: 'R1', capacity_mbps: 10 },
    { hop_no: 3, link_id: 'L3', from_node: 'R1', egress_interface: 'R1:eth1', ingress_interface: 'R3:eth0', to_node: 'R3', capacity_mbps: 10 },
    { hop_no: 4, link_id: 'L6', from_node: 'R3', egress_interface: 'R3:eth1', ingress_interface: 'database:eth0', to_node: 'database', capacity_mbps: 100 },
  ],
}

export const paths = [
  path,
  {
    from: 'client',
    to: 'checkout',
    links: ['L7', 'L2', 'L5'],
    routers: ['R1', 'R2'],
    hops: [hop(1, 'L7', 'client:eth0', 'R1:eth3', 100), hop(2, 'L2', 'R1:eth0', 'R2:eth0', 10), hop(3, 'L5', 'R2:eth1', 'checkout:eth0', 100)],
  },
  {
    from: 'checkout',
    to: 'dns',
    links: ['L5', 'L2', 'L4'],
    routers: ['R2', 'R1'],
    hops: [hop(1, 'L5', 'checkout:eth0', 'R2:eth1', 100), hop(2, 'L2', 'R2:eth0', 'R1:eth0', 10), hop(3, 'L4', 'R1:eth2', 'dns:eth0', 100)],
  },
]

// GET /api/trace-records
export const traceRecords = {
  records: [
    {
      trace_id: '4bf92f3577b34da6a3ce929d0e0e4736',
      span_id: '00f067aa0ba902b7',
      start_time: '2026-12-10T14:03:21.512Z',
      from: 'checkout',
      to: 'database',
      client_ms: 12.4,
      server_ms: 3.1,
      server_ms_source: 'pg_log',
      server_ms_status: 'measured',
      outside_db_ms: 9.3,
    },
    {
      trace_id: '5c1e2f3577b34da6a3ce929d0e0e4736',
      span_id: '11f067aa0ba902b7',
      start_time: '2026-12-10T14:03:22.004Z',
      from: 'checkout',
      to: 'database',
      client_ms: 1.02,
      server_ms: null,
      server_ms_source: 'pg_log',
      server_ms_status: 'unmatched',
      outside_db_ms: null,
    },
  ],
  skipped: { invalid_span: 0, unresolved_peer: 0 },
  truncated: false,
}
