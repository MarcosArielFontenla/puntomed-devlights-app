// @vitest-environment jsdom

import { afterEach, describe, expect, it, vi } from 'vitest'
import { createSession } from './session'
import { getJson } from '../../lib/api'
import type { Role } from './api'

const credentials = { email: 'demo@example.test', password: ' a fictional password ' }
const page = () => new AbortController().signal
const key = 'puntomed.identity.session'
const token = 'fictional.header.signature'
const grant = (expiresAt = Date.now() + 15000) =>
  Response.json({ accessToken: token, tokenType: 'Bearer', expiresAtUtc: new Date(expiresAt).toISOString() })
const me = (role: Role) => Response.json({ userId: 'user', role, patientId: role === 'Patient' ? 'patient' : null })

afterEach(() => {
  vi.restoreAllMocks()
  sessionStorage.clear()
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

describe('Identity session', () => {
  it.each(['Patient', 'Professional', 'Admin'] as const)('restores %s from /me after a reload and clears on logout', async (role) => {
    const expiresAt = Date.now() + 15000
    const fetch = vi.fn().mockResolvedValueOnce(grant(expiresAt)).mockResolvedValueOnce(me(role))
      .mockResolvedValueOnce(Response.json([])).mockResolvedValueOnce(me(role))
    vi.stubGlobal('fetch', fetch)
    const session = createSession()
    await session.signIn(credentials, page())
    expect(session.current()?.role).toBe(role)
    expect(JSON.parse(fetch.mock.calls[0][1].body)).toEqual(credentials)
    expect(fetch.mock.calls[0][1].headers).not.toHaveProperty('Authorization')
    expect(fetch.mock.calls[1][1].headers.Authorization).toBe(`Bearer ${token}`)
    await getJson('/api/directory/establishments')
    expect(fetch.mock.calls[2][1].headers).not.toHaveProperty('Authorization')
    expect(JSON.parse(sessionStorage.getItem(key)!)).toEqual({ token, expiresAt })
    session.stop()
    const reloaded = createSession()
    expect(reloaded.restoration()).toBe('pending')
    expect(reloaded.current()).toBeNull()
    await reloaded.restore()
    expect(fetch.mock.calls[3][0]).toMatch(/\/api\/auth\/me$/)
    expect(reloaded.current()?.role).toBe(role)
    reloaded.logout()
    expect(reloaded.current()).toBeNull()
    expect(sessionStorage.getItem(key)).toBeNull()
    await createSession().restore()
    expect(fetch).toHaveBeenCalledTimes(4)
  })

  it('expires at the original server deadline across repeated reloads', async () => {
    vi.useFakeTimers()
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(grant()).mockImplementation(() => me('Patient')))
    let session = createSession()
    await session.signIn(credentials, page())
    const stored = sessionStorage.getItem(key)
    for (const elapsed of [5000, 9999]) {
      vi.advanceTimersByTime(elapsed)
      session.stop()
      session = createSession()
      await session.restore()
      expect(sessionStorage.getItem(key)).toBe(stored)
    }
    expect(session.current()?.role).toBe('Patient')
    vi.advanceTimersByTime(1)
    expect(session.current()).toBeNull()
    expect(sessionStorage.getItem(key)).toBeNull()
  })

  it.each(['broken JSON', '{"token":"bad","expiresAt":9999999999999}', '{"token":"a.b.c","expiresAt":"tomorrow"}',
    '{"token":"a.b.c","expiresAt":1}'])('clears invalid storage before reaching /me (%s)', async (raw) => {
    sessionStorage.setItem(key, raw)
    const fetch = vi.fn()
    vi.stubGlobal('fetch', fetch)
    const session = createSession()
    await session.restore()
    expect(session.current()).toBeNull()
    expect(session.restoration()).toBe('idle')
    expect(sessionStorage.getItem(key)).toBeNull()
    expect(fetch).not.toHaveBeenCalled()
  })

  it.each([undefined, 403, 503])('retains the grant after a verification failure (%s) and supports retry', async (status) => {
    const stored = JSON.stringify({ token, expiresAt: Date.now() + 15000 })
    sessionStorage.setItem(key, stored)
    const fetch = vi.fn()
    if (status) fetch.mockResolvedValueOnce(new Response(null, { status }))
    else fetch.mockRejectedValueOnce(new TypeError('Network unavailable'))
    fetch.mockResolvedValueOnce(me('Admin'))
    vi.stubGlobal('fetch', fetch)
    const session = createSession()
    await session.restore()
    expect(session.current()).toBeNull()
    expect(session.restoration()).toBe('unavailable')
    expect(sessionStorage.getItem(key)).toBe(stored)
    await session.restore()
    expect(session.current()?.role).toBe('Admin')
    session.stop()
  })

  it('clears a stored session when /me rejects it with 401', async () => {
    sessionStorage.setItem(key, JSON.stringify({ token, expiresAt: Date.now() + 15000 }))
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(new Response(null, { status: 401 })))
    const session = createSession()
    await session.restore()
    expect(session.restoration()).toBe('idle')
    expect(sessionStorage.getItem(key)).toBeNull()
  })

  it('keeps login usable when sessionStorage is unavailable', async () => {
    vi.spyOn(window, 'sessionStorage', 'get').mockImplementation(() => {
      throw new DOMException('Storage unavailable', 'SecurityError')
    })
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(grant()).mockResolvedValueOnce(me('Patient')))
    const session = createSession()
    await session.restore()
    await session.signIn(credentials, page())
    expect(session.current()?.role).toBe('Patient')
    session.logout()
    expect(session.current()).toBeNull()
  })

  it('ignores a late successful restoration after logout', async () => {
    sessionStorage.setItem(key, JSON.stringify({ token, expiresAt: Date.now() + 15000 }))
    let resolveMe!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>((resolve) => { resolveMe = resolve })))
    const session = createSession()
    const restoring = session.restore()
    session.logout()
    resolveMe(me('Admin'))
    await restoring
    expect(session.current()).toBeNull()
    expect(session.restoration()).toBe('idle')
    expect(sessionStorage.getItem(key)).toBeNull()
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
    expect((fetch.mock.calls[2][1].headers as Headers).get('Authorization')).toBe(`Bearer ${token}`)

    const forbiddenRes = await session.authorizedFetch('/api/professionals/me')
    expect(forbiddenRes.status).toBe(403)
    expect(session.current()?.role).toBe('Professional')
    expect(sessionStorage.getItem(key)).not.toBeNull()

    const unauthRes = await session.authorizedFetch('/api/professionals/me')
    expect(unauthRes.status).toBe(401)
    expect(session.current()).toBeNull()
    expect(sessionStorage.getItem(key)).toBeNull()
  })
})
