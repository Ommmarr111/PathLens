import { RefreshCw } from 'lucide-react'

const time = (date) => date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' })

// "Live · updated 14:03:21" for polled data (or "Loaded …" when `live` is false), with an optional
// refresh button. The pulsing dot is the accent colour: it shows that data refreshes, not a status.
export default function LiveBadge({ updatedAt, loading, live = true, onRefresh }) {
  return (
    <div className="flex items-center gap-2 text-xs text-muted">
      {live && (
        <span className="relative flex size-2" aria-hidden="true">
          <span className="absolute inline-flex size-full animate-ping rounded-full bg-accent-light opacity-60 motion-reduce:hidden" />
          <span className="relative inline-flex size-2 rounded-full bg-accent-light" />
        </span>
      )}
      <span>
        {live ? 'Live' : 'Loaded'}
        {updatedAt ? ` · ${time(updatedAt)}` : loading ? ' · loading…' : ''}
      </span>
      {onRefresh && (
        <button
          type="button"
          onClick={onRefresh}
          aria-label="Refresh"
          title="Refresh"
          className="rounded-md p-1 hover:bg-card hover:text-text"
        >
          <RefreshCw className={`size-3.5 ${loading ? 'animate-spin motion-reduce:animate-none' : ''}`} aria-hidden="true" />
        </button>
      )}
    </div>
  )
}
