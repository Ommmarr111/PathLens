import { Activity, LayoutDashboard, Network, ShieldCheck, Siren, Timer } from 'lucide-react'

// Pages in sidebar order. Phase 2 pages are placeholders only: no logic in Phase 1.
// `icon` is what the collapsed sidebar shows.
export const NAV = [
  { path: 'overview', label: 'Overview', icon: LayoutDashboard },
  { path: 'topology', label: 'Topology', icon: Network },
  { path: 'traces', label: 'Traces', icon: Activity },
  { path: 'incidents', label: 'Incidents', icon: Siren, phase2: 'Incidents come in Phase 2.' },
  {
    path: 'uptime',
    label: 'Uptime / MTTR',
    icon: Timer,
    phase2: 'Uptime and mean time to recovery (MTTR) come in Phase 2.',
  },
  { path: 'sla', label: 'SLA', icon: ShieldCheck, phase2: 'Service level agreement (SLA) reports come in Phase 2.' },
]
