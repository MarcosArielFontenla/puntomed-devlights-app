import { apiUrl } from '../../lib/api'
import { getCurrentUser, IdentityError, login, type Credentials, type CurrentUser } from './api'

export function createSession() {
  let active: { token: string; expiresAt: number; user: CurrentUser } | null = null
  let lifetime = new AbortController()
  let expiry: ReturnType<typeof setTimeout> | undefined
  const listeners = new Set<() => void>()
  const publish = () => listeners.forEach((listener) => listener())

  function logout() {
    lifetime.abort()
    lifetime = new AbortController()
    clearTimeout(expiry)
    active = null
    publish()
  }

  return {
    subscribe(listener: () => void) {
      listeners.add(listener)
      return () => { listeners.delete(listener) }
    },
    current: () => active?.user ?? null,
    logout,
    async signIn(credentials: Credentials, pageSignal: AbortSignal) {
      logout()
      const signal = AbortSignal.any([lifetime.signal, pageSignal])
      const grant = await login(credentials, signal)
      signal.throwIfAborted()
      const user = await getCurrentUser(grant.token, signal)
      signal.throwIfAborted()
      const remaining = grant.expiresAt - Date.now()
      if (remaining <= 0) throw new IdentityError('Tu sesión terminó. Volvé a ingresar.', 401)
      active = { ...grant, user }
      expiry = setTimeout(logout, remaining)
      publish()
      return user
    },
    async requestProtected(path: string, init: RequestInit, pageSignal: AbortSignal): Promise<unknown> {
      if (!/^\/api\/[a-z0-9/-]+$/i.test(path)) throw new Error('Invalid protected API path.')
      const account = active
      if (!account || account.expiresAt <= Date.now()) {
        logout()
        throw new IdentityError('Tu sesión terminó. Volvé a ingresar.', 401)
      }

      const currentSession = lifetime.signal
      const signal = AbortSignal.any([pageSignal, currentSession])
      const headers = new Headers(init.headers)
      headers.set('Accept', 'application/json')
      headers.set('Authorization', `Bearer ${account.token}`)
      let response: Response
      try {
        response = await fetch(apiUrl(path), {
          ...init, headers, cache: 'no-store', credentials: 'omit', redirect: 'error',
          signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]),
        })
      } catch {
        signal.throwIfAborted()
        throw new IdentityError('No pudimos conectarnos con el servidor. Intentá de nuevo.')
      }
      signal.throwIfAborted()
      if (response.status === 401) {
        logout()
        throw new IdentityError('Tu sesión terminó. Volvé a ingresar.', 401)
      }
      if (response.status === 403) throw new IdentityError('No tenés permiso para gestionar este horario.', 403)
      if (response.status === 400) throw new IdentityError('El servidor rechazó las franjas. Revisá los horarios.', 400)
      if (!response.ok) throw new IdentityError('No pudimos completar la solicitud. Intentá de nuevo.', response.status)
      const data: unknown = await response.json().catch(() => null)
      signal.throwIfAborted()
      return data
    },
    async verify() {
      const session = active
      if (!session || session.expiresAt <= Date.now()) {
        logout()
        throw new IdentityError('Tu sesión terminó. Volvé a ingresar.', 401)
      }
      const signal = lifetime.signal
      try {
        const user = await getCurrentUser(session.token, signal)
        signal.throwIfAborted()
        active = { ...session, user }
        publish()
        return user
      } catch (error) {
        if (!signal.aborted && error instanceof IdentityError && error.status === 401) logout()
        throw error
      }
    },
  }
}
