import { useNavigate, useLocation, useEffect } from 'react-router'
import { useAuth } from './auth.js'

// Pages that need a signed-in user. Roles are equal for now: admin and viewer see the same pages.
export function RequireAuth({ children }) {
  const { user } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  useEffect(() => {
    if (!user) navigate('/login', { replace: true, state: { from: pathname } })
  }, [user, navigate, pathname])
  return user ? children : null
}

// Login and register: a signed-in user goes to the page RequireAuth sent them from, else Overview.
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
