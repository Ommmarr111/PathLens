// Pages in sidebar order. Phase 2 pages are placeholders only: no logic in Phase 1.
export const NAV = [
  { path: 'overview', label: 'Overview' },
  { path: 'topology', label: 'Topology' },
  { path: 'traces', label: 'Traces' },
  { path: 'incidents', label: 'Incidents', phase2: 'Incidents come in Phase 2.' },
  { path: 'uptime', label: 'Uptime / MTTR', phase2: 'Uptime and mean time to recovery (MTTR) come in Phase 2.' },
  { path: 'sla', label: 'SLA', phase2: 'Service level agreement (SLA) reports come in Phase 2.' },
]
