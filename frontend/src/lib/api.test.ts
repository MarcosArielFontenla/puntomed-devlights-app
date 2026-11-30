import { afterEach, expect, it, vi } from 'vitest'
import { checkHealth } from './api'

afterEach(() => vi.unstubAllGlobals())

it('consulta el endpoint de liveness y reconoce su respuesta', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json({ status: 'ok' }))
  vi.stubGlobal('fetch', fetchMock)
  await expect(checkHealth()).resolves.toBeUndefined()
  expect(fetchMock).toHaveBeenCalledWith(expect.stringMatching(/\/health$/), expect.any(Object))
})

it('rechaza un error HTTP aunque el cuerpo indique ok', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({ status: 'ok' }, { status: 503 })))
  await expect(checkHealth()).rejects.toThrow('HTTP 503')
})

it('rechaza una respuesta que no cumple el contrato', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({})))
  await expect(checkHealth()).rejects.toThrow('Respuesta de health inesperada')
})

it('propaga una falla de red', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
  await expect(checkHealth()).rejects.toThrow('Failed to fetch')
})
