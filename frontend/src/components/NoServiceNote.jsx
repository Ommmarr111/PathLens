import { CircleHelp } from 'lucide-react'

// For a network whose file names no service to watch: it is drawn, but nothing in it is measured.
export default function NoServiceNote() {
  return (
    <p role="status" className="flex items-start gap-2 rounded-lg border border-dashed border-strong px-4 py-3 text-sm text-muted">
      <CircleHelp className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      This network has no watched service, so there are no paths, incidents, uptime or SLA for it. The topology file names one under
      “monitoring”.
    </p>
  )
}
