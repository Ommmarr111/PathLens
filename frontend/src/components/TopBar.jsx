import { useAuth } from '../auth/auth.js'
import HealthPills from './HealthPills.jsx'

export default function TopBar({ title }) {
  const { user, logout } = useAuth()
  return (
    <header className="flex flex-wrap items-center justify-between gap-3 border-b border-card bg-surface px-6 py-3">
      <h1 className="text-lg font-semibold">{title}</h1>
      <div className="flex flex-wrap items-center gap-4">
        <HealthPills />
        <span className={`text-sm ${user ? '' : 'text-muted'}`}>
          {user ? `${user.username} · ${user.role}` : 'Not signed in'}
        </span>
        <button
          type="button"
          onClick={logout ?? undefined}
          disabled={!user || !logout}
          className="rounded-md border border-strong px-3 py-1 text-sm hover:bg-card disabled:cursor-not-allowed disabled:text-muted disabled:hover:bg-transparent"
        >
          Log out
        </button>
      </div>
    </header>
  )
}
