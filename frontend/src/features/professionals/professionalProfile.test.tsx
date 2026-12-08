import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { SessionProvider } from '../identity/SessionProvider'
import { fetchProfessionalAvailability, fetchProfessionalProfile } from './api'
import {
  buildBookingPath,
  buildLoginRedirectPath,
  ProfessionalProfileDetails,
  ProfileStatusMessage,
  type AvailabilityState,
} from './pages/ProfessionalProfile'
import type { PublicAvailability, PublicProfessionalProfile } from './types'

afterEach(() => vi.unstubAllGlobals())

const profile: PublicProfessionalProfile = {
  id: '7af043d5-8e8b-4b39-99de-68010c37c1d2',
  name: 'Dra. Ana Ejemplo',
  contact: 'ana@example.test',
  acceptsPrivateCare: true,
  specialty: { id: 'specialty-1', name: 'Clínica médica' },
  establishment: {
    id: 'establishment-1',
    name: 'Centro de Salud Demo',
    address: 'Av. Siempre Viva 123',
    contact: 'contacto@example.test',
    location: { id: 'location-1', name: 'Corrientes Capital' },
    province: 'Corrientes',
  },
  coverages: [{ id: 'coverage-1', name: 'Cobertura Demo' }],
}

const sampleAvailability: PublicAvailability = {
  professionalId: profile.id,
  timeZone: 'America/Argentina/Buenos_Aires',
  days: [
    {
      date: '2026-12-08',
      slots: [
        {
          startsAtUtc: '2026-12-08T12:00:00Z',
          endsAtUtc: '2026-12-08T12:30:00Z',
          localStartTime: '09:00',
          localEndTime: '09:30',
        },
        {
          startsAtUtc: '2026-12-08T12:30:00Z',
          endsAtUtc: '2026-12-08T13:00:00Z',
          localStartTime: '09:30',
          localEndTime: '10:00',
        },
      ],
    },
  ],
}

const renderDetails = (data: PublicProfessionalProfile, availabilityState?: AvailabilityState) =>
  renderToStaticMarkup(
    <MemoryRouter>
      <SessionProvider>
        <ProfessionalProfileDetails profile={data} availabilityState={availabilityState} />
      </SessionProvider>
    </MemoryRouter>,
  )

it('muestra los datos del contrato real y disponibilidad sin preselección inicial', () => {
  const html = renderDetails(profile, { status: 'ready', availability: sampleAvailability })
  expect(html).toContain('Dra. Ana Ejemplo')
  expect(html).toContain('Clínica médica')
  expect(html).toContain('Centro de Salud Demo')
  expect(html).toContain('Av. Siempre Viva 123')
  expect(html).toContain('Corrientes Capital, Corrientes')
  expect(html).toContain('ana@example.test')
  expect(html).toContain('contacto@example.test')
  expect(html).toContain('Cobertura Demo')
  expect(html).toContain('Consulta particular')
  expect(html).toContain('href="/profesionales"')
  expect(html).toContain('href="/profesionales?esp=Cl%C3%ADnica%20m%C3%A9dica"')
  expect(html).toContain('href="/centros/establishment-1"')
  expect(html).toContain('Disponibilidad de turnos')
  expect(html).toContain('2 libres')
  expect(html).toContain('Seleccioná un día para ver los horarios disponibles.')
  expect(html).toContain('Reservar turno')
  expect(html).toContain('disabled=""')
})

it('muestra estado vacío y deshabilita reservar cuando no hay horarios disponibles', () => {
  const html = renderDetails(profile, {
    status: 'ready',
    availability: { ...sampleAvailability, days: [] },
  })
  expect(html).toContain('no tiene horarios disponibles en los próximos días')
  expect(html).toContain('disabled=""')
})

it('muestra estado de error de disponibilidad sin ocultar la ficha del profesional', () => {
  const html = renderDetails(profile, { status: 'error' })
  expect(html).toContain('Dra. Ana Ejemplo')
  expect(html).toContain('No pudimos cargar los horarios disponibles en este momento')
  expect(html).toContain('disabled=""')
})

it('construye la ruta de reserva hacia /reservar y la redirección a /ingresar con returnTo', () => {
  const path = buildBookingPath(profile.id, sampleAvailability.days[0].slots[0])
  expect(path).toBe(
    `/reservar?professionalId=${encodeURIComponent(profile.id)}&startsAt=2026-12-08T12%3A00%3A00Z&endsAt=2026-12-08T12%3A30%3A00Z`,
  )
  expect(buildLoginRedirectPath(path)).toBe(`/ingresar?returnTo=${encodeURIComponent(path)}`)
})

it('muestra estados con main y mantiene el mensaje de atención particular sin coberturas', () => {
  const detailHtml = renderDetails({ ...profile, coverages: [] })
  expect(detailHtml).toContain('Consulta particular')
  expect(detailHtml).toContain('Consultando horarios disponibles…')

  const loadingHtml = renderToStaticMarkup(
    <MemoryRouter><ProfileStatusMessage status="loading" /></MemoryRouter>,
  )
  const missingHtml = renderToStaticMarkup(
    <MemoryRouter><ProfileStatusMessage status="not-found" /></MemoryRouter>,
  )
  const errorHtml = renderToStaticMarkup(
    <MemoryRouter><ProfileStatusMessage status="error" /></MemoryRouter>,
  )
  expect(loadingHtml).toContain('<main')
  expect(loadingHtml).toContain('Cargando ficha profesional…')
  expect(missingHtml).toContain('No encontramos este profesional')
  expect(missingHtml).toContain('href="/profesionales"')
  expect(errorHtml).toContain('problema de conexión o del servidor')
})

it('consulta el perfil solicitado a la API y traduce el 404 a perfil ausente', async () => {
  const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 404 }))
  vi.stubGlobal('fetch', fetchMock)

  const result = await fetchProfessionalProfile(profile.id)
  expect(result).toBeNull()
  expect(fetchMock).toHaveBeenCalledOnce()
  expect(String(fetchMock.mock.calls[0][0])).toContain(`/api/professionals/${profile.id}`)
})

it('consulta la disponibilidad pública del profesional y traduce 404 a null', async () => {
  const fetchMock = vi
    .fn()
    .mockResolvedValueOnce(
      new Response(JSON.stringify(sampleAvailability), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      }),
    )
    .mockResolvedValueOnce(new Response(null, { status: 404 }))
  vi.stubGlobal('fetch', fetchMock)

  const availability = await fetchProfessionalAvailability(profile.id)
  expect(availability).toEqual(sampleAvailability)
  expect(String(fetchMock.mock.calls[0][0])).toContain(`/api/professionals/${profile.id}/availability`)

  const missing = await fetchProfessionalAvailability(profile.id)
  expect(missing).toBeNull()
})
