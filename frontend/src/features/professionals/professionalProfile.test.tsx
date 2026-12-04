import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { fetchProfessionalProfile } from './api'
import { ProfessionalProfileDetails, ProfileStatusMessage } from './pages/ProfessionalProfile'
import type { PublicProfessionalProfile } from './types'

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

const renderDetails = (data: PublicProfessionalProfile) =>
  renderToStaticMarkup(
    <MemoryRouter>
      <ProfessionalProfileDetails profile={data} />
    </MemoryRouter>,
  )

it('muestra los datos del contrato real, breadcrumb y enlace al establecimiento', () => {
  const html = renderDetails(profile)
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
  expect(html).toContain('aria-label="Ruta de navegación"')
  expect(html).toContain('disabled=""')
})

it('muestra estados con main y mantiene el mensaje de atención particular sin coberturas', () => {
  const detailHtml = renderDetails({ ...profile, coverages: [] })
  expect(detailHtml).toContain('Consulta particular')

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
