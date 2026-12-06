import { IdentityError } from '../identity/api'
import type { AuthSession } from '../identity/session'
import { readWeek } from './schedule'

export async function requestWeek(session: AuthSession, init: RequestInit, signal: AbortSignal) {
  const user = session.current()
  const response = await session.authorizedFetch('/api/scheduling/me/weekly-schedule', init, signal)
  if (response.status === 401) throw new IdentityError('Tu sesión termin?. Volvé a ingresar.', 401)
  if (response.status === 403) throw new IdentityError('No tenés permiso para gestionar este horario.', 403)
  if (response.status === 400) throw new IdentityError('El servidor rechazó las franjas. Revisá los horarios.', 400)
  if (!response.ok) throw new IdentityError('No pudimos completar la solicitud. Intentá de nuevo.', response.status)

  const data: unknown = await response.json().catch(() => null)
  signal.throwIfAborted()
  if (session.current()?.userId !== user?.userId) throw new DOMException('Session changed.', 'AbortError')
  return readWeek(data)
}
