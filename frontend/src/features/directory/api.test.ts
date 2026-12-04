import { afterEach, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api'
import { getEstablishment, getEstablishments } from './api'

afterEach(() => vi.unstubAllGlobals())

const center = {
  id: 1,
  name: 'Clínica Demo Santa Lucía',
  address: 'Av. Demo 1234',
  localityId: 1,
  localityName: 'Corrientes',
  province: 'Corrientes',
  phone: '+54 379 000-0001',
  email: null,
}

it('pide el listado de centros al endpoint público', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json([center]))
  vi.stubGlobal('fetch', fetchMock)

  await expect(getEstablishments()).resolves.toEqual([center])
  expect(fetchMock).toHaveBeenCalledWith(
    expect.stringMatching(/\/api\/directory\/establishments$/),
    expect.any(Object),
  )
})

it('devuelve null cuando el centro no existe o está inactivo (404)', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 404 })))
  await expect(getEstablishment(999)).resolves.toBeNull()
})

it('lanza ApiError con el status ante un error del servidor', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({}, { status: 500 })))
  await expect(getEstablishments()).rejects.toMatchObject({ name: 'ApiError', status: 500 })
})

it('lanza ApiError cuando no hay conexión', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
  await expect(getEstablishments()).rejects.toBeInstanceOf(ApiError)
})