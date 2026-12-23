import { Activity, LayoutDashboard, Network, ShieldCheck, Siren, Timer } from 'lucide-react'

// Pages in menu order. `icon` is what the collapsed sidebar shows.
export const NAV = [
  { path: 'overview', label: 'Overview', icon: LayoutDashboard },
  { path: 'topology', label: 'Topology', icon: Network },
  { path: 'traces', label: 'Traces', icon: Activity },
  { path: 'incidents', label: 'Incidents', icon: Siren, subPages: true },
  { path: 'uptime', label: 'Uptime / MTTR', icon: Timer },
  { path: 'sla', label: 'SLA', icon: ShieldCheck },
]
