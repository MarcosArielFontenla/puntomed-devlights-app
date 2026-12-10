import { afterEach, expect, it, vi } from 'vitest'
import { ApiError } from '../../lib/api'
import { searchProfessionals } from '../professionals/api'
import { searchEstablishments } from './api'

afterEach(() => vi.unstubAllGlobals())

const professional = {
  id: '7af043d5-8e8b-4b39-99de-68010c37c1d2',
  name: 'Dra. Sofía Demo',
  acceptsPrivateCare: true,
  specialty: { id: 's-1', name: 'Cardiología' },
  establishment: {
    id: 'e-1',
    name: 'Clínica Demo Santa Lucía',
    address: 'Av. Demo 1234',
    contact: '+54 379 000-0001',
    location: { id: 'l-1', name: 'Corrientes' },
    province: 'Corrientes',
  },
  coverages: [{ id: 'c-1', name: 'OSDE' }],
}

it('busca profesionales enviando solo los filtros informados', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json([professional]))
  vi.stubGlobal('fetch', fetchMock)

  await expect(searchProfessionals({ localityId: 'l-1', specialtyId: 's-1', coverageId: 'c-1' })).resolves.toEqual([
    professional,
  ])
  expect(fetchMock).toHaveBeenCalledWith(
    expect.stringMatching(/\/api\/professionals\/search\?localityId=l-1&specialtyId=s-1&coverageId=c-1$/),
    expect.any(Object),
  )
})

it('busca profesionales sin filtros sin agregar query string', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json([]))
  vi.stubGlobal('fetch', fetchMock)

  await searchProfessionals({})
  expect(fetchMock).toHaveBeenCalledWith(
    expect.stringMatching(/\/api\/professionals\/search$/),
    expect.any(Object),
  )
})

it('busca establecimientos por especialidad en el endpoint del directorio', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json([]))
  vi.stubGlobal('fetch', fetchMock)

  await expect(searchEstablishments({ specialtyId: 's-1' })).resolves.toEqual([])
  expect(fetchMock).toHaveBeenCalledWith(
    expect.stringMatching(/\/api\/directory\/establishments\/search\?specialtyId=s-1$/),
    expect.any(Object),
  )
})

it('trata un 404 como lista vacía y lanza ApiError ante un error del servidor', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 404 })))
  await expect(searchProfessionals({})).resolves.toEqual([])

  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({}, { status: 500 })))
  await expect(searchEstablishments({})).rejects.toBeInstanceOf(ApiError)
})
it('pide solo los centros con guardia declarada combinando los demás filtros', async () => {
  const fetchMock = vi.fn().mockResolvedValue(Response.json([]))
  vi.stubGlobal('fetch', fetchMock)

  await searchEstablishments({ localityId: 'l-1', emergency24h: true })
  expect(fetchMock).toHaveBeenCalledWith(
    expect.stringMatching(/\/api\/directory\/establishments\/search\?localityId=l-1&emergency24h=true$/),
    expect.any(Object),
  )
})