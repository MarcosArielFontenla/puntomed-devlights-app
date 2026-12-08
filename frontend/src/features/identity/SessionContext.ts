import { createContext, useContext, useSyncExternalStore } from 'react'
import type { createSession } from './session'

export const SessionContext = createContext<ReturnType<typeof createSession> | null>(null)

export function useSession() {
  const session = useContext(SessionContext)
  if (!session) throw new Error('Identity session provider is missing.')
  const user = useSyncExternalStore(session.subscribe, session.current, session.current)
  return { session, user }
}
