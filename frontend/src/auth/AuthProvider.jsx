import { useEffect, useMemo, useState } from 'react'
import { logout as deleteTokenCookie } from '../api/client.generated.js'
import { AuthContext, clearSession, loadSession, saveSession, SESSION_EXPIRED } from './auth.js'
import { onOtherTabChange } from './sessionCookie.js'

export default function AuthProvider({ children }) {
  const [session, setSession] = useState(loadSession)
  const [expired, setExpired] = useState(false)

  // Sign out when the token expires, even if the tab stays open the whole time, or as soon as the
  // back-end refuses it (api/http.js).
  useEffect(() => {
    if (!session) return undefined
    const end = () => {
      setExpired(true)
      setSession(null)
    }
    const id = setTimeout(() => {
      clearSession()
      end()
    }, Math.max(0, session.expiresAt - Date.now()))
    window.addEventListener(SESSION_EXPIRED, end)
    return () => {
      clearTimeout(id)
      window.removeEventListener(SESSION_EXPIRED, end)
    }
  }, [session])

  // Keep open tabs in step: signing in or out in one tab applies to the others.
  useEffect(() => onOtherTabChange(() => setSession(loadSession())), [])

  const value = useMemo(
    () => ({
      user: session?.user ?? null,
      isAdmin: session?.user.role === 'admin',
      expired,
      signIn(loginResponse) {
        setExpired(false)
        setSession(saveSession(loginResponse))
      },
      logout() {
        clearSession()
        setExpired(false)
        setSession(null)
        // Only the back-end can delete its HttpOnly cookie. If it does not answer, the cookie stays
        // until the token ends, but this page is signed out. A demo sign-in has no such cookie.
        if (!session?.demo) deleteTokenCookie({ live: true }).catch(() => {})
      },
    }),
    [session, expired],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
