import { useEffect, useMemo, useState } from 'react'
import { AuthContext, clearSession, loadSession, saveSession } from './auth.js'

export default function AuthProvider({ children }) {
  const [session, setSession] = useState(loadSession)

  // Sign out when the session expires, even if the tab stays open the whole time.
  useEffect(() => {
    if (!session?.expiresAt) return
    const id = setTimeout(() => {
      clearSession()
      setSession(null)
    }, Math.max(0, session.expiresAt - Date.now()))
    return () => clearTimeout(id)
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
      signIn(loginResponse) {
        setSession(saveSession(loginResponse))
      },
      logout() {
        clearSession()
        setSession(null)
      },
    }),
    [session],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
