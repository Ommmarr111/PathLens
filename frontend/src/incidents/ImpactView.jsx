import { useMemo } from 'react'
import { useMonitoredPaths, useTopology } from '../api/live.js'
import ErrorNote from '../components/ErrorNote.jsx'
import { linkRows, nodeRows } from '../lib/health.js'
import { healthFromBundle, impactOf } from '../lib/impact.js'
import TopologyMap from '../topology/TopologyMap.jsx'

// FE-15: the suspect on the topology map, with every monitored path that crosses it highlighted.
export default function ImpactView({ suspect, bundle }) {
  const topology = useTopology()
  const paths = useMonitoredPaths()
  const health = useMemo(() => healthFromBundle(bundle), [bundle])
  const links = useMemo(() => linkRows(topology.data, health, null), [topology.data, health])
  const nodes = useMemo(() => nodeRows(topology.data, health), [topology.data, health])
  const impact = useMemo(
    () => (suspect && paths.data ? impactOf(suspect, paths.data, topology.data) : null),
    [suspect, paths.data, topology.data],
  )
  const affected = useMemo(() => impact?.paths.filter((p) => p.affected) ?? [], [impact])

  return (
    <div>
      <ErrorNote error={topology.error} prefix="Topology:" />
      <ErrorNote error={paths.error} prefix="Paths:" />
      <TopologyMap
        links={links}
        nodes={nodes}
        paths={affected}
        suspect={suspect?.id}
        label={suspect ? `Topology map: ${suspect.id} and the paths that cross it.` : 'Topology map.'}
      />
      <p className="mt-2 text-xs text-muted">
        Pink: the suspect. Moving dots: affected paths, in the direction of the calls. Line and border colours: health when the evidence was collected (grey dashed: unknown).
      </p>
      {impact && (
        <div className="mt-4 text-sm" aria-live="polite">
          <p>
            <span className="font-mono font-semibold">{suspect.id}</span>{' '}
            {affected.length
              ? `is on ${affected.length} of ${impact.paths.length} monitored paths. Services on them: ${impact.services.join(', ') || 'none'}.`
              : 'is on none of the monitored paths.'}
          </p>
          <ul className="mt-3 space-y-2">
            {impact.paths.map((p) => (
              <li
                key={`${p.from}>${p.to}`}
                className={`flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border px-3 py-2 ${p.affected ? 'border-accent/60 bg-accent/10' : 'border-card text-muted'}`}
              >
                <span className="font-mono">
                  {p.from} → {p.to}
                </span>
                <span className="text-xs text-muted">{p.carries}</span>
                <span className="font-mono text-xs">{p.links.join(' · ')}</span>
                <span className="ml-auto text-xs font-medium">{p.affected ? 'affected' : 'not affected'}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}
