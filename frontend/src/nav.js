import { Activity, LayoutDashboard, Network, ShieldCheck, Siren, Timer } from 'lucide-react'

// Pages in sidebar order, in two groups. `icon` is what the collapsed sidebar shows.
export const NAV = [
  { path: 'overview', label: 'Overview', icon: LayoutDashboard, group: 'live' },
  { path: 'topology', label: 'Topology', icon: Network, group: 'live' },
  { path: 'traces', label: 'Traces', icon: Activity, group: 'live' },
  { path: 'incidents', label: 'Incidents', icon: Siren, group: 'reliability', subPages: true },
  { path: 'uptime', label: 'Uptime / MTTR', icon: Timer, group: 'reliability' },
  { path: 'sla', label: 'SLA', icon: ShieldCheck, group: 'reliability' },
]
