import { useLocation, useNavigate } from 'react-router'
import { Compass, FlaskConical } from 'lucide-react'
import { useAuth } from '../auth/auth.js'
import { isDemo, setDemo } from '../demo/demo.js'
import { startTour } from '../demo/tour.js'
import BackgroundToggle from './BackgroundToggle.jsx'
import HealthPills from './HealthPills.jsx'

const ghost = 'inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-sm transition-colors'

export default function TopBar({ title }) {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const demo = isDemo()

  return (
    <header className="glass sticky top-0 z-20 flex flex-wrap items-center justify-between gap-3 border-b border-card/70 px-6 py-3">
      <h1 className="text-lg font-semibold">{title}</h1>
      <div className="flex flex-wrap items-center gap-3">
        <HealthPills />
        <button type="button" onClick={() => startTour(navigate, pathname)} className={`${ghost} border-strong hover:bg-card`}>
          <Compass className="size-4" aria-hidden="true" />
          Tour
        </button>
        <button
          id="tour-demo"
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
        <span className={`text-sm ${user ? '' : 'text-muted'}`}>{user ? `${user.username} · ${user.role}` : 'Not signed in'}</span>
        <button
          type="button"
          onClick={logout ?? undefined}
          disabled={!user || !logout}
          className={`${ghost} border-strong hover:bg-card disabled:cursor-not-allowed disabled:text-muted disabled:hover:bg-transparent`}
        >
          Log out
        </button>
      </div>
    </header>
  )
}
