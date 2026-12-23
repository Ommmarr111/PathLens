import { useEffect } from 'react'
import { useLocation, useNavigate } from 'react-router'
import { useAuth } from './auth.js'

// Pages that need a signed-in user. Viewer and admin see the same pages, because a viewer may call
// every GET (Phase 2 Technical Baseline §4.8). What only an admin may do is inside <AdminOnly>.
export function RequireAuth({ children }) {
  const { user } = useAuth()
  const navigate = useNavigate()
  const { pathname, search } = useLocation()
  useEffect(() => {
    if (!user) navigate('/login', { replace: true, state: { from: pathname + search } })
  }, [user, navigate, pathname, search])
  return user ? children : null
}

// Login: a signed-in user goes to the page RequireAuth sent them from, else Overview.
// This also does the redirect right after signing in.
export function PublicOnly({ children }) {
  const { user } = useAuth()
  const navigate = useNavigate()
  const { state } = useLocation()
  useEffect(() => {
    if (user) navigate(state?.from ?? '/overview', { replace: true })
  }, [user, navigate, state])
  return user ? null : children
}

// Controls for the admin role only (POST /api/analysis). The back-end checks the role as well:
// this only avoids showing a viewer a button that answers 403.
export function AdminOnly({ children, fallback = null }) {
  const { isAdmin } = useAuth()
  return isAdmin ? children : fallback
}
