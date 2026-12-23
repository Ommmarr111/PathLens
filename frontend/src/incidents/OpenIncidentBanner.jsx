import { Link } from 'react-router'
import { ArrowRight, Siren } from 'lucide-react'
import { useIncidents } from '../api/live.js'
import { formatDateTimeUtc } from '../lib/format.js'

// On the Overview: open incidents, with a link to each. Nothing when there are none. If the list
// cannot be loaded that is said, because silence would read as "no incidents".
export default function OpenIncidentBanner() {
  const { data, error } = useIncidents({ status: 'open', hours: 24 })
  if (error) return <p className="text-xs text-muted">Open incidents are unknown: the incident list did not load.</p>
  return (data?.incidents ?? []).map((incident) => (
    <Link
      key={incident.incident_id}
      to={`/incidents/${encodeURIComponent(incident.incident_id)}`}
      className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-xl border border-status-critical/60 bg-status-critical/10 px-4 py-3 hover:bg-status-critical/20"
    >
      <Siren className="size-5 shrink-0 text-status-critical" aria-hidden="true" />
      <span className="font-semibold">
        Open incident: {incident.affected_service} · {incident.symptom.kind}
      </span>
      <span className="text-sm text-muted">since {formatDateTimeUtc(incident.opened_at)}</span>
      <span className="ml-auto inline-flex items-center gap-1 text-sm">
        {incident.top_suspect ? `First suspect: ${incident.top_suspect.id}` : 'No suspect yet'}
        <ArrowRight className="size-3.5" aria-hidden="true" />
      </span>
    </Link>
  ))
}
