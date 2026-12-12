import { createContext, useContext, useSyncExternalStore } from 'react'
import type { AuthSession, createSession } from './session'

export const SessionContext = createContext<AuthSession | null>(null)
export const SessionRestorationContext = createContext<ReturnType<typeof createSession> | null>(null)

export function useSession() {
  const session = useContext(SessionContext)
  if (!session) throw new Error('Identity session provider is missing.')
  const user = useSyncExternalStore(session.subscribe, session.current, session.current)
  return { session, user }
}
