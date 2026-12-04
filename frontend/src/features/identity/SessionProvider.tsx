import { useEffect, useState, type ReactNode } from 'react'
import { createSession } from './session'
import { SessionContext } from './SessionContext'

export function SessionProvider({ children }: { children: ReactNode }) {
  const [session] = useState(createSession)
  useEffect(() => () => session.logout(), [session])
  return <SessionContext.Provider value={session}>{children}</SessionContext.Provider>
}
