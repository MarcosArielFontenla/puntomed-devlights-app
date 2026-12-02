import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { ApiError, getProfessionalProfile, type PublicProfessionalProfile } from './api'
import { ProfessionalProfileDetails, ProfileStatusMessage } from '../pages/ProfessionalProfile'

afterEach(() => vi.unstubAllGlobals())

const profile: PublicProfessionalProfile = {
  id: '7af043d5-8e8b-4b39-99de-68010c37c1d2',
  fullName: 'Dra. Ana Ejemplo',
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

it('muestra la ficha completa y sus coberturas', () => {
  const html = renderToStaticMarkup(<ProfessionalProfileDetails profile={profile} />)
  expect(html).toContain('Dra. Ana Ejemplo')
  expect(html).toContain('Clínica médica')
  expect(html).toContain('Centro de Salud Demo')
  expect(html).toContain('Av. Siempre Viva 123')
  expect(html).toContain('Corrientes Capital, Corrientes')
  expect(html).toContain('ana@example.test')
  expect(html).toContain('Cobertura Demo')
  expect(html).toContain('Ofrece atención particular.')
})

it('explica la atención particular cuando no hay coberturas', () => {
  const html = renderToStaticMarkup(
    <ProfessionalProfileDetails profile={{ ...profile, coverages: [] }} />,
  )
  expect(html).toContain('Ofrece atención particular.')
  expect(html).toContain('No declara coberturas aceptadas; ofrece atención particular.')
})

it('muestra el estado de carga', () => {
  const html = renderToStaticMarkup(<ProfileStatusMessage status="loading" />)
  expect(html).toContain('Cargando ficha profesional…')
})

it('traduce un 404 de la API al estado de ficha no encontrada', async () => {
  const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 404 }))
  vi.stubGlobal('fetch', fetchMock)

  const error = await getProfessionalProfile(profile.id).catch(value => value)
  expect(error).toBeInstanceOf(ApiError)
  expect(error.status).toBe(404)
  const html = renderToStaticMarkup(
    <MemoryRouter><ProfileStatusMessage status="not-found" /></MemoryRouter>,
  )
  expect(html).toContain('No encontramos este profesional')
})
