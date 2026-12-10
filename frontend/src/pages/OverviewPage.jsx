import { lazy, Suspense, useMemo } from 'react'
import { Link } from 'react-router'
import { motion } from 'motion/react'
import { ArrowRight, Cable, Gauge, Route, ScrollText, Waypoints } from 'lucide-react'
import { DEMO_PATH, useLinkMetrics, usePath, useTopology, useTopologyHealth, useTraceRecords } from '../api/live.js'
import AnimatedNumber from '../components/AnimatedNumber.jsx'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import Panel from '../components/Panel.jsx'
import PathFlow from '../components/PathFlow.jsx'
import Stagger from '../components/Stagger.jsx'
import StatusDot from '../components/StatusDot.jsx'
import TraceTable from '../components/TraceTable.jsx'
import UtilisationBars from '../components/UtilisationBars.jsx'
import { panelVariants } from '../lib/motion.js'
import { countBy, LINK_STATUSES, linkRows, NODE_STATUSES, nodeRows } from '../lib/health.js'

// three.js is loaded only when this page (or a sign-in page) opens.
const LiveBackground = lazy(() => import('../components/LiveBackground.jsx'))

function StatCards({ rows, title, icon: Icon, total, id }) {
  return (
    <Panel title={`${title} (${total})`} icon={Icon} id={id}>
      <ul className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        {rows.map(({ status, count }) => (
          <motion.li
            key={status}
            whileHover={{ y: -3 }}
            transition={{ type: 'spring', stiffness: 300, damping: 20 }}
            className="rounded-lg border border-card bg-background/50 p-3"
          >
            <AnimatedNumber value={count} className="block font-mono text-3xl font-semibold" />
            <p className="mt-1 flex items-center gap-1.5 text-xs text-muted">
              <StatusDot status={status} />
              {status}
            </p>
          </motion.li>
        ))}
      </ul>
    </Panel>
  )
}

export default function OverviewPage() {
  const topology = useTopology()
  const health = useTopologyHealth()
  const metrics = useLinkMetrics()
  const path = usePath()
  const traces = useTraceRecords(5)

  const links = useMemo(() => linkRows(topology.data, health.data, metrics.data), [topology.data, health.data, metrics.data])
  const nodes = useMemo(() => nodeRows(topology.data, health.data), [topology.data, health.data])
  const linkById = useMemo(() => new Map(links.map((l) => [l.id, l])), [links])
  const typeById = useMemo(() => Object.fromEntries(nodes.map((n) => [n.id, n.type])), [nodes])
  const pathLinks = (path.data?.links ?? []).map((id) => linkById.get(id)).filter(Boolean)

  return (
    <>
      <Suspense fallback={null}>
        <LiveBackground intensity={0.8} />
      </Suspense>
      <Stagger className="space-y-5">
        <motion.header variants={panelVariants} className="flex flex-wrap items-end justify-between gap-4 pt-2">
          <div>
            <p className="mb-2 inline-flex items-center gap-2 rounded-full border border-accent/40 bg-accent/10 px-3 py-1 text-xs text-accent-light">
              <Waypoints className="size-3.5" aria-hidden="true" />
              Topology {topology.data?.version_label ?? '—'} · {DEMO_PATH.from} → {DEMO_PATH.to}
            </p>
            <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">
              <span className="text-gradient">Network-aware</span> application monitoring
            </h1>
            <p className="mt-2 max-w-2xl text-sm text-muted">
              Every database call from checkout, matched with the links it crossed. Colours come from the back-end&apos;s
              health rules; grey dashed means there is no evidence yet.
            </p>
          </div>
          <LiveBadge updatedAt={health.updatedAt} loading={health.loading} />
        </motion.header>

        <ErrorNote error={topology.error} prefix="Topology:" />
        <ErrorNote error={health.error} prefix="Health:" />

        <div className="grid gap-5 lg:grid-cols-2">
          <StatCards id="tour-links" title="Links" icon={Cable} total={links.length} rows={countBy(links, LINK_STATUSES)} />
          <StatCards title="Nodes" icon={Waypoints} total={nodes.length} rows={countBy(nodes, NODE_STATUSES)} />
        </div>

        <Panel id="tour-path" title={`Path ${DEMO_PATH.from} → ${DEMO_PATH.to}`} icon={Route}>
          <ErrorNote error={path.error} />
          {path.data ? (
            <PathFlow path={path.data} linkById={linkById} typeById={typeById} />
          ) : (
            !path.error && <p className="text-sm text-muted">Loading the path…</p>
          )}
        </Panel>

        <Panel
            id="tour-util"
            title="Utilisation on the path"
            icon={Gauge}
            action={<LiveBadge updatedAt={metrics.updatedAt} loading={metrics.loading} />}
          >
            <ErrorNote error={metrics.error} />
            {pathLinks.length ? <UtilisationBars links={pathLinks} /> : <p className="text-sm text-muted">No path links yet.</p>}
          </Panel>
          <Panel
            title="Latest trace records"
            icon={ScrollText}
            action={<LiveBadge live={false} updatedAt={traces.updatedAt} loading={traces.loading} onRefresh={traces.refresh} />}
          >
            <ErrorNote error={traces.error} />
            {traces.data && <TraceTable records={traces.data.records} />}
            <Link to="/traces" className="mt-3 inline-flex items-center gap-1 text-sm text-accent-light hover:underline">
              All trace records <ArrowRight className="size-3.5" aria-hidden="true" />
            </Link>
          </Panel>
      </Stagger>
    </>
  )
}
