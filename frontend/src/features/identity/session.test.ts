import { afterEach, describe, expect, it, vi } from 'vitest'
import { createSession } from './session'
import { getJson } from '../../lib/api'
import type { Role } from './api'

const credentials = { email: 'demo@example.test', password: ' a fictional password ' }
const page = () => new AbortController().signal
const grant = () => Response.json({ accessToken: 'fictional-token', tokenType: 'Bearer', expiresAtUtc: new Date(Date.now() + 15000).toISOString() })
const me = (role: Role) => Response.json({ userId: 'user', role, patientId: role === 'Patient' ? 'patient' : null })

afterEach(() => {
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

describe('Identity session', () => {
  it.each(['Patient', 'Professional', 'Admin'] as const)('establishes %s from /me and clears on reload or logout', async (role) => {
    const fetch = vi.fn().mockResolvedValueOnce(grant()).mockResolvedValueOnce(me(role)).mockResolvedValueOnce(Response.json([]))
    vi.stubGlobal('fetch', fetch)
    const session = createSession()
    await session.signIn(credentials, page())
    expect(session.current()?.role).toBe(role)
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual(credentials)
    expect(fetch.mock.calls[0][1].headers).not.toHaveProperty('Authorization')
    expect(fetch.mock.calls[1][1].headers.Authorization).toBe('Bearer fictional-token')
    await getJson('/api/directory/establishments')
    expect(fetch.mock.calls[2][1].headers).not.toHaveProperty('Authorization')
    expect(createSession().current()).toBeNull()
    session.logout()
    expect(session.current()).toBeNull()
  })

  it('expires at the server-provided deadline', async () => {
    vi.useFakeTimers()
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Patient')))
    const session = createSession()
    await session.signIn(credentials, page())
    vi.advanceTimersByTime(14999)
    expect(session.current()?.role).toBe('Patient')
    vi.advanceTimersByTime(1)
    expect(session.current()).toBeNull()
  })

  it.each([401, 403])('handles a protected %i without exposing the server error body', async (status) => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Patient'))
      .mockResolvedValueOnce(Response.json({ title: 'internal information' }, { status })))
    const session = createSession()
    await session.signIn(credentials, page())
    await expect(session.verify()).rejects.toMatchObject({
      status,
      message: status === 401 ? 'Tu sesión terminó. Volvé a ingresar.' : 'No tenés permiso para acceder a este recurso.',
    })
    expect(session.current()?.role ?? null).toBe(status === 403 ? 'Patient' : null)
    session.logout()
  })

  it('prevents a pending /me response from restoring a logged-out session', async () => {
    let resolveMe!: (response: Response) => void
    const fetch = vi.fn().mockResolvedValueOnce(grant()).mockImplementationOnce(() =>
      new Promise<Response>((resolve) => { resolveMe = resolve }))
    vi.stubGlobal('fetch', fetch)
    const session = createSession()
    const result = session.signIn(credentials, page())
    const rejected = expect(result).rejects.toMatchObject({ name: 'AbortError' })
    await vi.waitFor(() => expect(fetch).toHaveBeenCalledTimes(2))
    session.logout()
    resolveMe(me('Admin'))
    await rejected
    expect(session.current()).toBeNull()
  })

  it('does not clear a newer session when an old protected request returns 401', async () => {
    let resolveOld!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Patient'))
      .mockImplementationOnce(() => new Promise<Response>((resolve) => { resolveOld = resolve }))
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Professional')))
    const session = createSession()
    await session.signIn(credentials, page())
    const oldRequest = session.verify()
    const rejected = expect(oldRequest).rejects.toMatchObject({ status: 401 })
    await session.signIn(credentials, page())
    resolveOld(new Response(null, { status: 401 }))
    await rejected
    expect(session.current()?.role).toBe('Professional')
    session.logout()
  })

  it.each([200, 401])('rejects late authorizedFetch status %i after account switching', async (status) => {
    let resolveOld!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Professional'))
      .mockImplementationOnce(() => new Promise<Response>((resolve) => { resolveOld = resolve }))
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Patient')))

    const session = createSession()
    await session.signIn(credentials, page())
    const pending = session.authorizedFetch('/api/scheduling/me/weekly-schedule', {}, page())
    const rejected = expect(pending).rejects.toMatchObject({ name: 'AbortError' })
    await session.signIn(credentials, page())
    resolveOld(new Response(null, { status }))
    await rejected
    expect(session.current()?.role).toBe('Patient')
    session.logout()
  })

  it('attaches Bearer token in authorizedFetch, logs out on 401, and keeps session on 403', async () => {
    const fetch = vi.fn()
      .mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Professional'))
      .mockResolvedValueOnce(Response.json({ id: 'prof-1' }, { status: 200 }))
      .mockResolvedValueOnce(new Response(null, { status: 403 }))
      .mockResolvedValueOnce(new Response(null, { status: 401 }))
    vi.stubGlobal('fetch', fetch)

    const session = createSession()
    await expect(session.authorizedFetch('/api/professionals/me')).rejects.toMatchObject({ status: 401 })

    await session.signIn(credentials, page())
    const okRes = await session.authorizedFetch('/api/professionals/me')
    expect(okRes.status).toBe(200)
    expect((fetch.mock.calls[2][1].headers as Headers).get('Authorization')).toBe('Bearer fictional-token')

    const forbiddenRes = await session.authorizedFetch('/api/professionals/me')
    expect(forbiddenRes.status).toBe(403)
    expect(session.current()?.role).toBe('Professional')

    const unauthRes = await session.authorizedFetch('/api/professionals/me')
    expect(unauthRes.status).toBe(401)
    expect(session.current()).toBeNull()
  })
})
