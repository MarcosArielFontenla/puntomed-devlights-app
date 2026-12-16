import { useContext, useSyncExternalStore } from 'react'
import { Outlet, useLocation, useNavigate } from 'react-router'
import { SessionRestorationContext } from './SessionContext'

export function SessionRestorationBoundary() {
  const location = useLocation()
  const navigate = useNavigate()
  const session = useContext(SessionRestorationContext)
  if (!session) throw new Error('Identity restoration provider is missing.')
  const restoration = useSyncExternalStore(session.subscribe, session.restoration, session.restoration)

  // Evitar que el guard privado redirija al login mientras el router reemplaza la entrada.
  const leaving = useSyncExternalStore(session.subscribe, session.leaving, session.leaving)
  if (leaving === location.key) return null
  if (restoration === 'idle') return <Outlet />

  const pending = restoration === 'pending'
  return (
    <div>
      <p role="status">{pending ? 'Verificando tu sesión…' : 'No pudimos verificar tu sesión.'}</p>
      {!pending && <button type="button" onClick={() => void session.restore()}>Volver a intentar</button>}
      <button type="button" onClick={() => {
        session.logout(location.key)
        navigate('/', { replace: true })
      }}>Cerrar sesión</button>
    </div>
  )
}
