import { useMemo, useState } from 'react'
import { AnimatePresence } from 'motion/react'
import { Cable, Network } from 'lucide-react'
import { DEMO_PATH, useLinkMetrics, usePath, useTopology, useTopologyHealth } from '../api/live.js'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import Metric from '../components/Metric.jsx'
import Panel from '../components/Panel.jsx'
import Stagger from '../components/Stagger.jsx'
import StatusDot, { StatusLabel } from '../components/StatusDot.jsx'
import { formatPct } from '../lib/format.js'
import { linkRows, nodeRows } from '../lib/health.js'
import LinkDetails from '../topology/LinkDetails.jsx'
import TopologyMap from '../topology/TopologyMap.jsx'

const LEGEND = [
  ['ok', 'ok / reachable'],
  ['warning', 'warning'],
  ['critical', 'critical / unreachable'],
  ['unknown', 'unknown (dashed)'],
]

export default function TopologyPage() {
  const topology = useTopology()
  const health = useTopologyHealth()
  const metrics = useLinkMetrics()
  const path = usePath()
  const [selected, setSelected] = useState(null)

  const links = useMemo(() => linkRows(topology.data, health.data, metrics.data), [topology.data, health.data, metrics.data])
  const nodes = useMemo(() => nodeRows(topology.data, health.data), [topology.data, health.data])
  const paths = useMemo(() => (path.data ? [path.data] : []), [path.data])
  const pathLinks = path.data?.links ?? []
  // Another network may not have these two nodes; then there is no path to show, and no error.
  const hasPath = [DEMO_PATH.from, DEMO_PATH.to].every((id) => nodes.some((n) => n.id === id))
  const selectedLink = links.find((l) => l.id === selected)
  const toggle = (id) => setSelected((s) => (s === id ? null : id))

  return (
    <Stagger className="space-y-5">
      <ErrorNote error={topology.error} prefix="Topology:" />
      <ErrorNote error={health.error} prefix="Health (the map is grey until it answers):" />
      <ErrorNote error={hasPath ? path.error : null} prefix={`Path ${DEMO_PATH.from} → ${DEMO_PATH.to}:`} />

      <div className={`grid gap-5 ${selectedLink ? 'xl:grid-cols-[minmax(0,1fr)_22rem]' : ''}`}>
        <Panel
          id="tour-map"
          title={`Topology ${topology.data?.version_label ?? ''}`}
          icon={Network}
          action={<LiveBadge updatedAt={health.updatedAt} loading={health.loading} />}
        >
          <TopologyMap links={links} nodes={nodes} paths={paths} selected={selected} onSelect={setSelected} />
          <ul className="mt-3 flex flex-wrap gap-x-5 gap-y-2 text-xs text-muted">
            {LEGEND.map(([status, label]) => (
              <li key={status} className="flex items-center gap-1.5">
                <StatusDot status={status} />
                {label}
              </li>
            ))}
            {hasPath && (
              <li className="flex items-center gap-1.5">
                <span className="flex h-2.5 w-7 items-center justify-around rounded-full bg-accent/50" aria-hidden="true">
                  <span className="size-1.5 rounded-full bg-text ring-2 ring-glow-cyan/40" />
                  <span className="size-1.5 rounded-full bg-text ring-2 ring-glow-cyan/40" />
                </span>
                path {DEMO_PATH.from} → {DEMO_PATH.to}
              </li>
            )}
            <li>Thicker line: more capacity</li>
            <li className="ml-auto">Select a link for its metrics. Ctrl + scroll zooms, nodes can be dragged.</li>
          </ul>
        </Panel>
        <AnimatePresence>
          {selectedLink && (
            <LinkDetails
              key={selectedLink.id}
              link={selectedLink}
              onClose={() => setSelected(null)}
              rateWindow={metrics.data?.rate_window_s}
              lossWindow={metrics.data?.loss_window_s}
            />
          )}
        </AnimatePresence>
      </div>

      <Panel title="Links" icon={Cable} action={<LiveBadge updatedAt={metrics.updatedAt} loading={metrics.loading} />}>
        <ErrorNote error={metrics.error} prefix="Link metrics:" />
        <div className="overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-xs text-muted">
              <tr className="border-b border-card">
                <th className="py-2 pr-4 font-medium">Link</th>
                <th className="py-2 pr-4 font-medium">Ends (a → b)</th>
                <th className="py-2 pr-4 text-right font-medium">Capacity</th>
                <th className="py-2 pr-4 font-medium">Status</th>
                <th className="py-2 pr-4 text-right font-medium">Util. a → b</th>
                <th className="py-2 pr-4 text-right font-medium">Util. b → a</th>
                <th className="py-2 pr-4 text-right font-medium">Loss max</th>
                <th className="py-2 font-medium">Reasons</th>
              </tr>
            </thead>
            <tbody>
              {links.map((l) => {
                const directions = l.metrics?.directions ?? []
                const ab = directions.find((d) => d.from_node === l.from)
                const ba = directions.find((d) => d.from_node === l.to)
                return (
                  <tr
                    key={l.id}
                    onClick={() => toggle(l.id)}
                    className={`cursor-pointer border-b border-card transition-colors last:border-0 hover:bg-card/50 ${selected === l.id ? 'bg-accent/10' : ''}`}
                  >
                    <td className="py-2 pr-4 font-mono text-xs">
                      <button type="button" onClick={(e) => (e.stopPropagation(), toggle(l.id))} className="hover:text-accent-light" aria-pressed={selected === l.id}>
                        {l.id}
                      </button>
                      {pathLinks.includes(l.id) && <span className="ml-2 rounded bg-accent/20 px-1 text-[10px] text-accent-light">path</span>}
                    </td>
                    <td className="py-2 pr-4 font-mono text-xs whitespace-nowrap">
                      {l.a} → {l.b}
                    </td>
                    <td className="py-2 pr-4 text-right font-mono text-xs">{l.capacity_mbps} Mbps</td>
                    <td className="py-2 pr-4">
                      <StatusLabel status={l.status} />
                    </td>
                    <td className="py-2 pr-4 text-right text-xs">{ab ? <Metric value={ab.util_pct} status={ab.status} format={formatPct} /> : '—'}</td>
                    <td className="py-2 pr-4 text-right text-xs">{ba ? <Metric value={ba.util_pct} status={ba.status} format={formatPct} /> : '—'}</td>
                    <td className="py-2 pr-4 text-right font-mono text-xs">{formatPct(l.loss_pct_max)}</td>
                    <td className="py-2 text-xs text-muted">{l.reasons.join(', ') || '—'}</td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </Panel>
    </Stagger>
  )
}
