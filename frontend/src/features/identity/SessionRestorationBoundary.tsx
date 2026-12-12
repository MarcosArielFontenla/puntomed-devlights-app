import { useContext, useSyncExternalStore } from 'react'
import { Outlet } from 'react-router'
import { SessionRestorationContext } from './SessionContext'

export function SessionRestorationBoundary() {
  const session = useContext(SessionRestorationContext)
  if (!session) throw new Error('Identity restoration provider is missing.')
  const restoration = useSyncExternalStore(session.subscribe, session.restoration, session.restoration)

  if (restoration === 'idle') return <Outlet />

  const pending = restoration === 'pending'
  return (
    <div>
      <p role="status">{pending ? 'Verificando tu sesión…' : 'No pudimos verificar tu sesión.'}</p>
      {!pending && <button type="button" onClick={() => void session.restore()}>Volver a intentar</button>}
      <button type="button" onClick={session.logout}>Cerrar sesión</button>
    </div>
  )
}
