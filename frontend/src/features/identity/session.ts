import { apiUrl } from '../../lib/api'
import { getCurrentUser, IdentityError, login, type Credentials, type CurrentUser } from './api'
import { readGrant, writeGrant, type SessionGrant } from './sessionStorage'

export function createSession() {
  let active: (SessionGrant & { user: CurrentUser }) | null = null
  let restoration: 'idle' | 'pending' | 'unavailable' = readGrant() ? 'pending' : 'idle'
  let lifetime = new AbortController()
  let expiry: ReturnType<typeof setTimeout> | undefined
  const listeners = new Set<() => void>()
  const publish = () => listeners.forEach((listener) => listener())

  function stop() {
    lifetime.abort()
    lifetime = new AbortController()
    clearTimeout(expiry)
    active = null
  }

  let leavingKey: string | undefined
  function logout(locationKey?: string) {
    leavingKey = locationKey
    stop()
    writeGrant(null)
    restoration = 'idle'
    publish()
  }

  function activate(grant: SessionGrant, user: CurrentUser) {
    active = { ...grant, user }
    restoration = 'idle'
    publish()
  }

  async function restore() {
    const grant = readGrant()
    if (active) return
    if (!grant || grant.expiresAt <= Date.now()) {
      logout()
      return
    }

    stop()
    const signal = lifetime.signal
    restoration = 'pending'
    expiry = setTimeout(logout, grant.expiresAt - Date.now())
    publish()
    try {
      const user = await getCurrentUser(grant.token, signal)
      if (signal.aborted) return
      if (grant.expiresAt <= Date.now()) {
        logout()
        return
      }
      activate(grant, user)
    } catch (error) {
      if (signal.aborted) return
      if (error instanceof IdentityError && error.status === 401) {
        logout()
        return
      }
      restoration = 'unavailable'
      publish()
    }
  }

  return {
    subscribe(listener: () => void) {
      listeners.add(listener)
      return () => { listeners.delete(listener) }
    },
    current: () => active?.user ?? null,
    restoration: () => restoration,
    leaving: () => leavingKey,
    restore,
    stop,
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
      writeGrant(grant)
      expiry = setTimeout(logout, remaining)
      activate(grant, user)
      return user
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
    async authorizedFetch(path: string, init: RequestInit = {}, pageSignal?: AbortSignal): Promise<Response> {
      const session = active
      if (!session || session.expiresAt <= Date.now()) {
        logout()
        throw new IdentityError('Tu sesión terminó. Volvé a ingresar.', 401)
      }
      const sessionSignal = lifetime.signal
      const signals: AbortSignal[] = [sessionSignal, AbortSignal.timeout(10000)]
      if (pageSignal) signals.push(pageSignal)
      const signal = AbortSignal.any(signals)

      const headers = new Headers(init.headers)
      if (!headers.has('Accept')) headers.set('Accept', 'application/json')
      headers.set('Authorization', `Bearer ${session.token}`)

      let response: Response
      try {
        response = await fetch(apiUrl(path), {
          ...init,
          headers,
          cache: 'no-store',
          credentials: 'omit',
          redirect: 'error',
          signal,
        })
      } catch (error) {
        if (pageSignal?.aborted || sessionSignal.aborted) throw error
        throw new IdentityError('No pudimos conectarnos con el servidor. Intentá de nuevo.')
      }

      sessionSignal.throwIfAborted()
      if (response.status === 401) {
        logout()
      }
      pageSignal?.throwIfAborted()
      return response
    },
  }
}

export type AuthSession = Omit<ReturnType<typeof createSession>, 'restore' | 'restoration' | 'stop' | 'leaving'>
