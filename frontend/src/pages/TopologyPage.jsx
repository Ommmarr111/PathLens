import { useMemo } from 'react'
import Panel from '../components/Panel.jsx'
import SampleDataNote from '../components/SampleDataNote.jsx'
import StatusDot, { StatusLabel } from '../components/StatusDot.jsx'
import { topology, topologyHealth } from '../fake/examples.js'
import { formatPct } from '../lib/format.js'
import { linkRows, nodeRows } from '../lib/health.js'
import TopologyMap from '../topology/TopologyMap.jsx'

const LEGEND = [
  ['ok', 'ok / reachable'],
  ['warning', 'warning'],
  ['critical', 'critical / unreachable'],
  ['unknown', 'unknown (dashed)'],
]

export default function TopologyPage() {
  const links = useMemo(() => linkRows(topology, topologyHealth), [])
  const nodes = useMemo(() => nodeRows(topology, topologyHealth), [])

  return (
    <>
      <SampleDataNote />
      <Panel title={`Topology ${topology.version_label ?? ''}`}>
        <TopologyMap links={links} nodes={nodes} />
        <ul className="mt-3 flex flex-wrap gap-4 text-xs text-muted">
          {LEGEND.map(([status, label]) => (
            <li key={status} className="flex items-center gap-1.5">
              <StatusDot status={status} />
              {label}
            </li>
          ))}
        </ul>
      </Panel>
      <Panel title="Links" className="mt-4">
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-xs text-muted">
              <tr className="border-b border-card">
                <th className="py-2 pr-4 font-medium">Link</th>
                <th className="py-2 pr-4 font-medium">Ends (a → b)</th>
                <th className="py-2 pr-4 text-right font-medium">Capacity</th>
                <th className="py-2 pr-4 font-medium">Status</th>
                <th className="py-2 pr-4 text-right font-medium">Util. max</th>
                <th className="py-2 pr-4 text-right font-medium">Loss max</th>
                <th className="py-2 font-medium">Reasons</th>
              </tr>
            </thead>
            <tbody>
              {links.map((l) => (
                <tr key={l.id} className="border-b border-card last:border-0">
                  <td className="py-2 pr-4 font-mono text-xs">{l.id}</td>
                  <td className="py-2 pr-4 font-mono text-xs whitespace-nowrap">
                    {l.a} → {l.b}
                  </td>
                  <td className="py-2 pr-4 text-right font-mono text-xs">{l.capacity_mbps} Mbps</td>
                  <td className="py-2 pr-4">
                    <StatusLabel status={l.status} />
                  </td>
                  <td className="py-2 pr-4 text-right font-mono text-xs">{formatPct(l.util_pct_max)}</td>
                  <td className="py-2 pr-4 text-right font-mono text-xs">{formatPct(l.loss_pct_max)}</td>
                  <td className="py-2 text-xs text-muted">{l.reasons.join(', ') || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
    </>
  )
}
