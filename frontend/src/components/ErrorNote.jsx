import { TriangleAlert } from 'lucide-react'
import { problemMessage } from '../api/problems.js'

// The reason a request failed, in one sentence. Shown with the data it affects, which is then
// drawn as unknown (grey, dashed), never as an old value.
export default function ErrorNote({ error, prefix }) {
  if (!error) return null
  return (
    <p role="status" className="mb-3 flex items-start gap-2 rounded-lg border border-status-critical/40 bg-status-critical/10 px-3 py-2 text-sm">
      <TriangleAlert className="mt-0.5 size-4 shrink-0 text-status-critical" aria-hidden="true" />
      <span>
        {prefix && <span className="font-medium">{prefix} </span>}
        {problemMessage(error)}
      </span>
    </p>
  )
}
