import { createContext, useContext } from 'react'

// The signed-in user, shaped like LoginResponse.user in the contract: { username, role }.
// No login yet (FE-2 adds the login screen and a provider), so the default is "not signed in".
export const AuthContext = createContext({ user: null, logout: null })

export const useAuth = () => useContext(AuthContext)
