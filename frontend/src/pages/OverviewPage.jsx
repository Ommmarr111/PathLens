import { Fragment, useMemo } from 'react'
import { Link } from 'react-router'
import Panel from '../components/Panel.jsx'
import SampleDataNote from '../components/SampleDataNote.jsx'
import StatusDot from '../components/StatusDot.jsx'
import TraceTable from '../components/TraceTable.jsx'
import { path, topology, topologyHealth, traceRecords } from '../fake/examples.js'
import { countBy, linkRows, nodeRows } from '../lib/health.js'

function Counts({ rows }) {
  return (
    <ul className="grid grid-cols-2 gap-2 sm:grid-cols-4">
      {rows.map(({ status, count }) => (
        <li key={status} className="rounded-md border border-card p-3">
          <p className="font-mono text-2xl">{count}</p>
          <p className="mt-1 flex items-center gap-1.5 text-xs text-muted">
            <StatusDot status={status} />
            {status}
          </p>
        </li>
      ))}
    </ul>
  )
}

export default function OverviewPage() {
  const links = useMemo(() => linkRows(topology, topologyHealth), [])
  const nodes = useMemo(() => nodeRows(topology, topologyHealth), [])
  const linkStatus = new Map(links.map((l) => [l.id, l.status]))

  return (
    <>
      <SampleDataNote />
      <div className="grid gap-4 lg:grid-cols-2">
        <Panel title={`Links (${links.length})`}>
          <Counts rows={countBy(links, ['ok', 'warning', 'critical', 'unknown'])} />
        </Panel>
        <Panel title={`Nodes (${nodes.length})`}>
          <Counts rows={countBy(nodes, ['reachable', 'unreachable', 'unknown'])} />
        </Panel>
      </div>
      <Panel title={`Path ${path.from} → ${path.to}`} className="mt-4">
        <ol className="flex flex-wrap items-center gap-2 font-mono text-xs">
          <li>{path.from}</li>
          {path.hops.map((hop) => (
            <Fragment key={hop.hop_no}>
              <li className="flex items-center gap-1.5 rounded border border-card px-2 py-1 text-muted">
                <StatusDot status={linkStatus.get(hop.link_id)} />
                {hop.link_id}
              </li>
              <li>{hop.to_node}</li>
            </Fragment>
          ))}
        </ol>
      </Panel>
      <Panel title="Latest trace records" className="mt-4">
        <TraceTable records={traceRecords.records.slice(0, 5)} />
        <Link to="/traces" className="mt-3 inline-block text-sm text-accent-light hover:underline">
          All trace records
        </Link>
      </Panel>
    </>
  )
}
