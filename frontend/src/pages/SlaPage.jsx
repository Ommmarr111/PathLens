import { useMemo, useState } from 'react'
import { CalendarDays, Download, ShieldCheck, TrendingUp } from 'lucide-react'
import { exportSlaReport } from '../api/client.generated.js'
import { useSlaReport, useTopology } from '../api/live.js'
import { problemMessage } from '../api/problems.js'
import ErrorNote from '../components/ErrorNote.jsx'
import NoServiceNote from '../components/NoServiceNote.jsx'
import Panel from '../components/Panel.jsx'
import Segmented from '../components/Segmented.jsx'
import Stagger from '../components/Stagger.jsx'
import StatTile from '../components/StatTile.jsx'
import StatusDot from '../components/StatusDot.jsx'
import TrendChart from '../components/TrendChart.jsx'
import { daysBetween, lastDays } from '../lib/days.js'
import { formatDuration, formatUptime } from '../lib/format.js'
import { dayPoints } from '../lib/trend.js'

const PRESETS = [
  ['7', 'Last 7 days'],
  ['30', 'Last 30 days'],
  ['90', 'Last 90 days'],
]
const MAX_DAYS = 92 // contract: listSlaReports

function periodError({ from, to }) {
  if (!from || !to) return 'Choose both days.'
  if (to < from) return 'The last day is before the first day.'
  if (daysBetween(from, to) > MAX_DAYS) return `Choose at most ${MAX_DAYS} days.`
  return ''
}

// Saves text as a file from the browser.
function saveFile(name, text, type) {
  const url = URL.createObjectURL(new Blob([text], { type }))
  const a = Object.assign(document.createElement('a'), { href: url, download: name })
  a.click()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

function DownloadButton({ from, to, service, disabled }) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function download() {
    setBusy(true)
    setError('')
    try {
      // The file comes from the back-end (GET /api/sla/reports/export), with the token, so it
      // cannot be a plain link.
      saveFile(`sla-${service}-${from}-${to}.csv`, await exportSlaReport({ service, from_day: from, to_day: to, format: 'csv' }), 'text/csv')
    } catch (e) {
      setError(problemMessage(e))
    } finally {
      setBusy(false)
    }
  }
  return (
    <div className="flex flex-wrap items-center gap-2">
      {error && (
        <span role="alert" className="text-xs text-status-critical">
          {error}
        </span>
      )}
      <button
        type="button"
        onClick={download}
        disabled={busy || disabled}
        className="inline-flex items-center gap-2 rounded-lg bg-accent px-3 py-1.5 text-sm font-medium hover:brightness-110 disabled:cursor-not-allowed disabled:opacity-50"
      >
        <Download className="size-4" aria-hidden="true" />
        {busy ? 'Preparing…' : 'Download CSV'}
      </button>
    </div>
  )
}

function Verdict({ met, target }) {
  if (target === null) return <span className="text-muted">No target set</span>
  if (met === null) return <span className="text-muted">No data</span>
  return (
    <span className="inline-flex items-center gap-2">
      <StatusDot status={met ? 'ok' : 'critical'} />
      {met ? 'Met' : 'Missed'}
    </span>
  )
}

const DateField = ({ label, ...input }) => (
  <label className="flex items-center gap-2 text-sm text-muted">
    {label}
    <input type="date" className="rounded-md border border-strong bg-background px-2 py-1 text-sm text-text outline-none focus:border-accent" {...input} />
  </label>
)

function Report({ report, period, dimmed }) {
  const { total, days, sla_target_pct: target } = report
  const points = useMemo(
    () => dayPoints(report.from_day, report.to_day, days).map((p) => ({ ...p, value: p.uptime })),
    [report.from_day, report.to_day, days],
  )
  const length = daysBetween(report.from_day, report.to_day)
  return (
    <>
      <div id="tour-sla" className="grid gap-5 md:grid-cols-2 xl:grid-cols-4">
        <StatTile label={`Uptime of ${report.service}`} value={formatUptime(total.uptime_pct)} note={`${total.days_with_data} of ${length} days have data`} />
        <StatTile
          label="SLA target"
          value={<Verdict met={total.met} target={target} />}
          note={target === null ? 'The team has not agreed on one (SLA_TARGET_PCT)' : `Target ${formatUptime(target)}`}
        />
        <StatTile label="Incidents" value={total.incidents_opened} note={`${total.incidents_resolved} resolved`} />
        <StatTile label="Mean time to resolve (MTTR)" value={formatDuration(total.mttr_s)} note="Over the resolved incidents" />
      </div>
      <Panel title="Uptime per day" icon={TrendingUp}>
        <TrendChart
          name="Uptime per day, in percent"
          points={points}
          format={formatUptime}
          max={100}
          reference={target === null ? undefined : { value: target, label: `Target ${formatUptime(target)}` }}
          dimmed={dimmed}
        />
      </Panel>
      <Panel title="Days (UTC)" icon={CalendarDays} action={<DownloadButton {...period} service={report.service} disabled={days.length === 0} />}>
        {days.length === 0 ? (
          <p className="text-sm text-muted">No day of this period has a report yet. A day is added a few minutes after it ends.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-xs text-muted">
                <tr className="border-b border-card">
                  <th className="py-2 pr-4 font-medium">Day</th>
                  <th className="py-2 pr-4 text-right font-medium">Uptime</th>
                  <th className="py-2 pr-4 text-right font-medium">Probes</th>
                  <th className="py-2 pr-4 text-right font-medium">Opened</th>
                  <th className="py-2 pr-4 text-right font-medium">Resolved</th>
                  <th className="py-2 text-right font-medium">MTTR</th>
                </tr>
              </thead>
              <tbody className="tabular-nums">
                {days.toReversed().map((d) => (
                  <tr key={d.day} className="border-b border-card last:border-0">
                    <td className="py-2 pr-4 font-mono text-xs">{d.day}</td>
                    <td className="py-2 pr-4 text-right">
                      {d.uptime_pct === null ? <span className="text-muted italic">{d.uptime_status}</span> : formatUptime(d.uptime_pct)}
                    </td>
                    <td className="py-2 pr-4 text-right">{d.probe_samples.toLocaleString('en')}</td>
                    <td className="py-2 pr-4 text-right">{d.incidents_opened}</td>
                    <td className="py-2 pr-4 text-right">{d.incidents_resolved}</td>
                    <td className="py-2 text-right whitespace-nowrap">{formatDuration(d.mttr_s)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Panel>
    </>
  )
}

function LoadedReport({ period }) {
  const report = useSlaReport(period)
  return (
    <>
      <ErrorNote error={report.error} />
      {report.data && <Report report={report.data} period={period} dimmed={report.loading} />}
      {!report.data && !report.error && <p className="text-sm text-muted">Loading the report…</p>}
    </>
  )
}

// FE-13: the service level agreement (SLA) report for a period of UTC days, and its export.
export default function SlaPage() {
  const [period, setPeriod] = useState(() => lastDays(7))
  const [yesterday] = useState(() => lastDays(1).to)
  const topology = useTopology()
  const error = periodError(period)
  const preset = PRESETS.find(([n]) => {
    const p = lastDays(Number(n))
    return p.from === period.from && p.to === period.to
  })

  if (topology.data && !topology.data.monitoring) return <NoServiceNote />

  return (
    <Stagger className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <ShieldCheck className="size-5 text-accent-light" aria-hidden="true" />
        <Segmented label="Period" options={PRESETS} value={preset?.[0]} onChange={(n) => setPeriod(lastDays(Number(n)))} />
        <DateField label="From" max={yesterday} value={period.from} onChange={(e) => setPeriod({ ...period, from: e.target.value })} />
        <DateField label="To" max={yesterday} value={period.to} onChange={(e) => setPeriod({ ...period, to: e.target.value })} />
      </div>
      {error ? (
        <p role="alert" className="text-sm text-status-critical">
          {error}
        </p>
      ) : (
        <LoadedReport period={period} />
      )}
    </Stagger>
  )
}
