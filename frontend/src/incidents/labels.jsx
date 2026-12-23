import StatusDot from '../components/StatusDot.jsx'

// An open incident is a problem now (red), a resolved one is over (green). Always with the word.
export function IncidentStatusLabel({ status }) {
  return (
    <span className="inline-flex items-center gap-1.5">
      <StatusDot status={{ open: 'critical', resolved: 'ok' }[status]} />
      {status}
    </span>
  )
}

// network, database, dns, application. Not a status, so it has no status colour.
export function LayerTag({ layer }) {
  if (!layer) return <span className="text-muted">—</span>
  return <span className="rounded border border-accent/50 bg-accent/15 px-1.5 py-px text-xs">{layer}</span>
}
