// server_ms_status: "measured" = filled indigo, "estimated" = dashed outline and italic,
// every other status (unmatched, ambiguous, out_of_bounds, source_unavailable) = grey.
export default function ServerMsBadge({ status }) {
  const style =
    status === 'measured'
      ? 'border-accent bg-accent text-text'
      : status === 'estimated'
        ? 'border-dashed border-accent-light italic text-accent-light'
        : 'border-strong bg-card text-muted'
  return <span className={`rounded border px-1.5 py-px text-xs ${style}`}>{status}</span>
}
