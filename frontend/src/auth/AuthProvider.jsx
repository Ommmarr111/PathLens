import { useEffect, useMemo, useState } from 'react'
import { AuthContext, clearSession, loadSession, saveSession, SESSION_EXPIRED } from './auth.js'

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
  useEffect(() => {
    const onStorage = () => setSession(loadSession())
    window.addEventListener('storage', onStorage)
    return () => window.removeEventListener('storage', onStorage)
  }, [])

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
      },
    }),
    [session, expired],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
