import { useEffect, useState, type ReactNode } from 'react'
import { createSession } from './session'
import { SessionContext, SessionRestorationContext } from './SessionContext'

export function SessionProvider({ children }: { children: ReactNode }) {
  const [session] = useState(createSession)
  useEffect(() => {
    void session.restore()
    return session.stop
  }, [session])
  return (
    <SessionContext.Provider value={session}>
      <SessionRestorationContext.Provider value={session}>{children}</SessionRestorationContext.Provider>
    </SessionContext.Provider>
  )
}
