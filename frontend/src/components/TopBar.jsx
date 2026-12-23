import { Link, useLocation, useNavigate } from 'react-router'
import { Compass, FlaskConical } from 'lucide-react'
import { useHealth } from '../api/useHealth.js'
import { useAuth } from '../auth/auth.js'
import { isDemo, setDemo } from '../demo/demo.js'
import { startTour } from '../demo/tour.js'
import BackgroundToggle from './BackgroundToggle.jsx'
import HealthPills from './HealthPills.jsx'
import Logo from './Logo.jsx'
import MobileMenu from './MobileMenu.jsx'

const ghost = 'inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-sm transition-colors'

// Tour, demo, animation, user and log out: in the bar on wide screens, in the menu on narrow ones.
// `demoId` marks the demo button for the tour; `onAction` closes the menu.
function Controls({ demoId, onAction }) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const demo = isDemo()

  return (
    <>
      <button
        type="button"
        onClick={() => {
          onAction?.()
          startTour(navigate, pathname)
        }}
        className={`${ghost} border-strong hover:bg-card`}
      >
        <Compass className="size-4" aria-hidden="true" />
        Tour
      </button>
      <button
        id={demoId}
        type="button"
        onClick={() => setDemo(!demo)}
        aria-pressed={demo}
        title={demo ? 'Leave demo mode (use the back-end)' : 'Demo mode: the contract’s example data'}
        className={`${ghost} ${demo ? 'border-glow-fuchsia/60 bg-glow-fuchsia/15 text-text' : 'border-strong hover:bg-card'}`}
      >
        <FlaskConical className="size-4" aria-hidden="true" />
        Demo {demo ? 'on' : 'off'}
      </button>
      <BackgroundToggle />
      {/* In the menu the user and "Log out" share the last row. */}
      <div className="flex items-center justify-between gap-3 max-lg:mt-2 max-lg:w-full">
        <span className={`min-w-0 truncate text-sm ${user ? '' : 'text-muted'}`}>
          {user ? `${user.username} · ${user.role}` : 'Not signed in'}
        </span>
        <button
          type="button"
          onClick={logout ?? undefined}
          disabled={!user || !logout}
          className={`${ghost} shrink-0 border-strong hover:bg-card disabled:cursor-not-allowed disabled:text-muted disabled:hover:bg-transparent`}
        >
          Log out
        </button>
      </div>
    </>
  )
}

export default function TopBar({ title }) {
  const health = useHealth()

  return (
    <header className="glass sticky top-0 z-20 flex items-center justify-between gap-3 border-b border-card/70 px-4 py-2 sm:px-6 lg:flex-wrap lg:py-3">
      <div className="flex min-w-0 items-center gap-2.5">
        <Link to="/" title="PathLens" aria-label="PathLens" className="shrink-0 lg:hidden">
          <Logo className="size-7" />
        </Link>
        <h1 className="truncate text-lg font-semibold">{title}</h1>
      </div>

      <div className="hidden flex-wrap items-center gap-3 lg:flex">
        <HealthPills id="tour-health" state={health} />
        <Controls demoId="tour-demo" />
      </div>

      <div className="flex shrink-0 items-center gap-2 lg:hidden">
        <HealthPills id="tour-health-compact" state={health} compact />
        <MobileMenu>
          {(close) => (
            <>
              <HealthPills state={health} className="mb-2 w-full" />
              <Controls onAction={close} />
            </>
          )}
        </MobileMenu>
      </div>
    </header>
  )
}
