import { Link, useNavigate, useSearchParams } from 'react-router'
import { Siren } from 'lucide-react'
import { useIncidents } from '../api/live.js'
import ErrorNote from '../components/ErrorNote.jsx'
import LiveBadge from '../components/LiveBadge.jsx'
import Panel from '../components/Panel.jsx'
import Segmented from '../components/Segmented.jsx'
import Stagger from '../components/Stagger.jsx'
import { IncidentStatusLabel, LayerTag } from '../incidents/labels.jsx'
import { formatConfidence, formatDateTimeUtc, formatDuration } from '../lib/format.js'

const RANGES = [
  ['24', '24 hours'],
  ['168', '7 days'],
  ['720', '30 days'],
  ['2160', '90 days'],
]
const STATUSES = [
  ['all', 'All'],
  ['open', 'Open'],
  ['resolved', 'Resolved'],
]
const allowed = (options, value, fallback) => (options.some(([v]) => v === value) ? value : fallback)

// FE-11: incidents opened in the chosen period, newest first. The filters are in the address, so
// going back from an incident keeps them.
export default function IncidentsPage() {
  const [params, setParams] = useSearchParams()
  const navigate = useNavigate()
  const hours = allowed(RANGES, params.get('hours'), '24')
  const status = allowed(STATUSES, params.get('status'), 'all')
  const incidents = useIncidents({ status: status === 'all' ? undefined : status, hours: Number(hours) })
  const rows = incidents.data?.incidents ?? []
  const set = (name) => (value) => setParams({ hours, status, [name]: value }, { replace: true })

  return (
    <Stagger className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <Segmented label="Period" options={RANGES} value={hours} onChange={set('hours')} />
        <Segmented label="Status" options={STATUSES} value={status} onChange={set('status')} />
      </div>
      <Panel
        id="tour-incidents"
        title="Incidents"
        icon={Siren}
        action={<LiveBadge updatedAt={incidents.updatedAt} loading={incidents.loading} />}
      >
        <ErrorNote error={incidents.error} />
        {!incidents.data && !incidents.error && <p className="text-sm text-muted">Loading incidents…</p>}
        {incidents.data && rows.length === 0 && (
          <p className="py-8 text-center text-sm text-muted">No {status === 'all' ? '' : `${status} `}incidents in this period.</p>
        )}
        {rows.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-xs text-muted">
                <tr className="border-b border-card">
                  <th className="py-2 pr-4 font-medium">Incident</th>
                  <th className="py-2 pr-4 font-medium">Status</th>
                  <th className="py-2 pr-4 font-medium">Opened</th>
                  <th className="py-2 pr-4 text-right font-medium">Duration</th>
                  <th className="py-2 pr-4 font-medium">Service</th>
                  <th className="py-2 pr-4 font-medium">Symptom</th>
                  <th className="py-2 pr-4 font-medium">Layer</th>
                  <th className="py-2 font-medium" title="Rank 1 of the latest valid rule-engine answer">
                    First suspect
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((i) => {
                  const to = `/incidents/${encodeURIComponent(i.incident_id)}`
                  return (
                    <tr
                      key={i.incident_id}
                      onClick={() => navigate(to)}
                      className="cursor-pointer border-b border-card transition-colors last:border-0 hover:bg-card/50"
                    >
                      <td className="py-2.5 pr-4 font-mono text-xs">
                        <Link to={to} onClick={(e) => e.stopPropagation()} className="text-accent-light hover:underline">
                          {i.incident_id}
                        </Link>
                      </td>
                      <td className="py-2.5 pr-4">
                        <IncidentStatusLabel status={i.status} />
                      </td>
                      <td className="py-2.5 pr-4 font-mono text-xs whitespace-nowrap">{formatDateTimeUtc(i.opened_at)}</td>
                      <td className="py-2.5 pr-4 text-right whitespace-nowrap">{formatDuration(i.duration_s)}</td>
                      <td className="py-2.5 pr-4">{i.affected_service}</td>
                      <td className="py-2.5 pr-4" title={i.symptom.description}>
                        {i.symptom.kind}
                      </td>
                      <td className="py-2.5 pr-4">
                        <LayerTag layer={i.top_suspect?.layer} />
                      </td>
                      <td className="py-2.5 whitespace-nowrap">
                        {i.top_suspect ? (
                          <>
                            <span className="font-mono font-semibold">{i.top_suspect.id}</span>{' '}
                            <span className="text-xs text-muted">{formatConfidence(i.top_suspect.confidence)}</span>
                          </>
                        ) : (
                          <span className="text-muted">none yet</span>
                        )}
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}
        {incidents.data?.truncated && <p className="mt-3 text-xs text-muted">Only the newest {rows.length} incidents are shown.</p>}
      </Panel>
    </Stagger>
  )
}
