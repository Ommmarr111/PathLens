import { useState } from 'react'
import { Timer, TrendingUp } from 'lucide-react'
import { useTopology, useTrend } from '../api/live.js'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import NoServiceNote from '../components/NoServiceNote.jsx'
import Panel from '../components/Panel.jsx'
import Segmented from '../components/Segmented.jsx'
import Stagger from '../components/Stagger.jsx'
import StatTile from '../components/StatTile.jsx'
import TrendChart from '../components/TrendChart.jsx'
import { formatDuration, formatUptime, isMissing } from '../lib/format.js'
import { RANGES } from '../lib/trend.js'

const pick = (points, field) => points.map((p) => ({ ...p, value: p[field] }))

// FE-12: uptime and mean time to resolve (MTTR) of the service that the network's file names.
export default function UptimePage() {
  const [range, setRange] = useState('24h')
  const trend = useTrend(range)
  const topology = useTopology()
  const monitoring = topology.data?.monitoring
  const { uptime, mttr, points } = trend.data ?? {}
  const { slice, days } = RANGES[range]

  if (topology.data && !monitoring) return <NoServiceNote />

  return (
    <Stagger className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Segmented label="Period" options={Object.entries(RANGES).map(([key, r]) => [key, r.label])} value={range} onChange={setRange} />
        <LiveBadge live={false} updatedAt={trend.updatedAt} loading={trend.loading} onRefresh={trend.refresh} />
      </div>
      <ErrorNote error={trend.error} />
      {!trend.data && !trend.error && <p className="text-sm text-muted">Loading…</p>}

      {trend.data && (
        <>
          <ErrorNote error={uptime.error} prefix="Uptime is incomplete:" />
          <ErrorNote error={mttr.error} prefix="MTTR is incomplete:" />
          <div id="tour-uptime" className="grid gap-5 md:grid-cols-3">
            <StatTile
              label={`Uptime of ${monitoring?.service ?? 'the service'}`}
              value={formatUptime(uptime.pct)}
              note={uptime.samples ? `${uptime.samples.toLocaleString('en')} probes from ${monitoring?.client_node ?? 'the client'}` : 'No probes in this period'}
            />
            <StatTile
              label="Mean time to resolve (MTTR)"
              value={formatDuration(mttr.seconds)}
              note={mttr.seconds === null && !mttr.error ? 'No incident was resolved in this period' : 'From opened to resolved'}
            />
            <StatTile
              label="Incidents resolved"
              value={mttr.resolved ?? '—'}
              note={isMissing(mttr.open) ? 'In the days that have ended (UTC)' : `${mttr.open} still open`}
            />
          </div>
          <Panel title={`Uptime per ${slice}`} icon={TrendingUp}>
            <TrendChart name={`Uptime per ${slice}, in percent`} points={pick(points, 'uptime')} format={formatUptime} max={100} dimmed={trend.loading} />
          </Panel>
          <Panel title={`Mean time to resolve per ${slice}`} icon={Timer}>
            <TrendChart name={`Mean time to resolve per ${slice}`} kind="bar" seconds points={pick(points, 'mttr')} format={formatDuration} dimmed={trend.loading} />
          </Panel>
          <p className="text-xs text-muted">
            Uptime is the share of HTTP probes that the service answered. A gap means no data, not 0.{' '}
            {days ? 'This period uses the daily SLA rows: whole UTC days, without today.' : 'Times are in UTC.'}
          </p>
        </>
      )}
    </Stagger>
  )
}
