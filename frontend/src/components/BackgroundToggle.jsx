import { Pause, Sparkles } from 'lucide-react'
import { prefersReducedMotion, setBackgroundAnimation, useBackgroundAnimation } from '../lib/background.js'

// Switches the live background's animation on and off (lib/background.js).
// With reduced motion in the OS the background is always still, so the button is disabled.
export default function BackgroundToggle({ className = '' }) {
  const on = useBackgroundAnimation()
  const reduced = prefersReducedMotion()
  const active = on && !reduced
  const Icon = active ? Sparkles : Pause

  return (
    <button
      type="button"
      onClick={() => setBackgroundAnimation(!on)}
      disabled={reduced}
      aria-pressed={active}
      title={
        reduced
          ? 'The background is still: your system asks for reduced motion'
          : active
            ? 'Stop the background animation'
            : 'Start the background animation'
      }
      className={`inline-flex items-center gap-1.5 rounded-lg border border-strong px-2.5 py-1 text-sm transition-colors hover:bg-card disabled:cursor-not-allowed disabled:text-muted disabled:hover:bg-transparent ${className}`}
    >
      <Icon className="size-4" aria-hidden="true" />
      Animation {active ? 'on' : 'off'}
    </button>
  )
}
