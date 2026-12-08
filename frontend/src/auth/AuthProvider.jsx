import { useMemo, useState } from 'react'
import { AuthContext, clearSession, loadSession, saveSession } from './auth.js'

export default function AuthProvider({ children }) {
  const [session, setSession] = useState(loadSession)

  const value = useMemo(
    () => ({
      user: session?.user ?? null,
      signIn(loginResponse) {
        saveSession(loginResponse)
        setSession(loginResponse)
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
