import { createContext, useContext } from 'react'

// The signed-in session: { user, signIn, logout }. `user` is shaped like LoginResponse.user in the
// contract: { username, role }, or null when nobody is signed in. Provided by AuthProvider.jsx.
export const AuthContext = createContext({ user: null, signIn: null, logout: null })

export const useAuth = () => useContext(AuthContext)

// Kept in sessionStorage: it survives a page reload and is cleared when the tab closes.
const STORAGE_KEY = 'pathlens.session'

export function loadSession() {
  try {
    const session = JSON.parse(sessionStorage.getItem(STORAGE_KEY))
    return session?.user?.username ? session : null
  } catch {
    return null
  }
}

// `loginResponse` is a LoginResponse: { access_token, token_type, user }.
export function saveSession(loginResponse) {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify(loginResponse))
}

export function clearSession() {
  sessionStorage.removeItem(STORAGE_KEY)
}
