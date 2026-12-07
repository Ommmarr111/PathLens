// Pages in sidebar order. Each shows an EmptyState until its own task builds it.
// Phase 2 pages are placeholders only: no logic in Phase 1.
export const PAGES = [
  { path: 'overview', label: 'Overview', empty: ['No data yet', 'Live data is not connected yet.'] },
  { path: 'topology', label: 'Topology', empty: ['No map yet', 'The topology map is not built yet.'] },
  { path: 'traces', label: 'Traces', empty: ['No traces yet', 'Trace records are not connected yet.'] },
  { path: 'incidents', label: 'Incidents', phase2: true, empty: ['Coming in Phase 2', 'Incidents come in Phase 2.'] },
  {
    path: 'uptime',
    label: 'Uptime / MTTR',
    phase2: true,
    empty: ['Coming in Phase 2', 'Uptime and mean time to recovery (MTTR) come in Phase 2.'],
  },
  {
    path: 'sla',
    label: 'SLA',
    phase2: true,
    empty: ['Coming in Phase 2', 'Service level agreement (SLA) reports come in Phase 2.'],
  },
]
