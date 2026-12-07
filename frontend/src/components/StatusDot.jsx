// Link status (ok | warning | critical | unknown) or node status (reachable | unreachable | unknown).
// Unknown, or any value we do not know, is a hollow dashed grey ring: never green.
const FILL = {
  ok: 'bg-status-ok',
  reachable: 'bg-status-ok',
  warning: 'bg-status-warning',
  critical: 'bg-status-critical',
  unreachable: 'bg-status-critical',
}

export default function StatusDot({ status }) {
  const fill = FILL[status] ?? 'border border-dashed border-status-unknown'
  return <span className={`inline-block size-2.5 shrink-0 rounded-full ${fill}`} aria-hidden="true" />
}

export function StatusLabel({ status }) {
  return (
    <span className="inline-flex items-center gap-1.5">
      <StatusDot status={status} />
      {FILL[status] ? status : 'unknown'}
    </span>
  )
}
