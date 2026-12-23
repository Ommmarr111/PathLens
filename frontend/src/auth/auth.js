import { createContext, useContext } from 'react'
import { deleteSessionCookie, readSessionCookie, writeSessionCookie } from './sessionCookie.js'

/* The signed-in session: { user, isAdmin, expired, signIn, logout }. `user` is LoginResponse.user in
   the contract, { username, role }, or null when nobody is signed in. `expired` is true when the
   session ended by itself (not with "Log out"). Provided by AuthProvider.jsx. */
export const AuthContext = createContext({ user: null, isAdmin: false, expired: false, signIn: null, logout: null })

export const useAuth = () => useContext(AuthContext)

/* Kept in a cookie (sessionCookie.js) so it survives closing the tab or the browser, until
   `expiresAt` (epoch milliseconds). That is the token's own lifetime (`expires_in_s`, set by the
   back-end): after it the back-end refuses the token, so a longer session would only show errors. */
localStorage.removeItem('pathlens.session') // where the token was kept before the cookie

export function loadSession() {
  const session = readSessionCookie()
  if (!session?.user?.username || session.token_type !== 'bearer' || !session.access_token) return null
  return session.expiresAt > Date.now() ? session : null
}

// `loginResponse` is a LoginResponse: { access_token, token_type, expires_in_s, user }. Returns the stored session.
export function saveSession(loginResponse) {
  const session = { ...loginResponse, expiresAt: Date.now() + loginResponse.expires_in_s * 1000 }
  writeSessionCookie(session, loginResponse.expires_in_s)
  return session
}

export const clearSession = deleteSessionCookie

// Called by api/http.js when the back-end refuses a token. Ignored if the user has signed in again
// since that request was sent. AuthProvider listens for the event.
export const SESSION_EXPIRED = 'pathlens:session-expired'
export function expireSession(token) {
  const current = loadSession()
  if (current && current.access_token !== token) return
  clearSession()
  window.dispatchEvent(new Event(SESSION_EXPIRED))
}
