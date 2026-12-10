import { FlaskConical } from 'lucide-react'
import { isDemo, setDemo } from '../demo/demo.js'

// On every page in demo mode, so nobody mistakes the contract's examples for lab results.
export default function DemoBanner() {
  if (!isDemo()) return null
  return (
    <div role="note" className="flex flex-wrap items-center justify-center gap-x-3 gap-y-1 border-b border-dashed border-glow-fuchsia/50 bg-glow-fuchsia/10 px-4 py-1.5 text-xs">
      <FlaskConical className="size-3.5 text-glow-fuchsia" aria-hidden="true" />
      <span>
        <strong className="font-semibold">Demo mode:</strong> the contract&apos;s example responses, not lab results.
      </span>
      <button type="button" onClick={() => setDemo(false)} className="underline underline-offset-2 hover:text-text">
        Use the back-end
      </button>
    </div>
  )
}
