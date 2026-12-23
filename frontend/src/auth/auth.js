import { createContext, useContext } from 'react'

/* The signed-in session: { user, signIn, logout }. `user` is shaped like LoginResponse.user in the
   contract: { username, role }, or null when nobody is signed in. Provided by AuthProvider.jsx.*/
export const AuthContext = createContext({ user: null, signIn: null, logout: null })

export const useAuth = () => useContext(AuthContext)

/* Kept in localStorage so it survives closing the tab or the browser, until `expiresAt`
   (epoch milliseconds) passes. Signing in again starts a fresh period. */
const STORAGE_KEY = 'pathlens.session'
export const SESSION_LIFETIME_MS = 2 * 24 * 60 * 60 * 1000 // 2 days

export function loadSession() {
  try {
    const session = JSON.parse(localStorage.getItem(STORAGE_KEY))
    if (!session?.user?.username) return null
    if (!(session.expiresAt > Date.now())) {
      clearSession()
      return null
    }
    return session
  } catch {
    return null
  }
}

// `loginResponse` is a LoginResponse: { access_token, token_type, user }. Returns the stored session.
export function saveSession(loginResponse) {
  const session = { ...loginResponse, expiresAt: Date.now() + SESSION_LIFETIME_MS }
  localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
  return session
}

export function clearSession() {
  localStorage.removeItem(STORAGE_KEY)
}
