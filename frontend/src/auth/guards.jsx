import { Navigate, useLocation } from 'react-router'
import { useAuth } from './auth.js'

// Pages that need a signed-in user. Roles are equal for now: admin and viewer see the same pages.
export function RequireAuth({ children }) {
  const { user } = useAuth()
  const { pathname } = useLocation()
  if (!user) return <Navigate to="/login" replace state={{ from: pathname }} />
  return children
}

// Login and register: a signed-in user goes to the page RequireAuth sent them from, else Overview.
// This also does the redirect right after signing in.
export function PublicOnly({ children }) {
  const { user } = useAuth()
  const { state } = useLocation()
  if (user) return <Navigate to={state?.from ?? '/overview'} replace />
  return children
}
