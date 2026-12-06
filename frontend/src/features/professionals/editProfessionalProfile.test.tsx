// @vitest-environment jsdom

import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { App } from '../../app/App'
import { createSession } from '../identity/session'
import { SessionContext } from '../identity/SessionContext'
import { EditProfessionalProfilePage } from './pages/EditProfessionalProfilePage'
import type { MyProfessionalProfile } from './types'

let container: HTMLDivElement
let root: Root
let fetchApi: ReturnType<typeof vi.fn>

const initialProfile: MyProfessionalProfile = {
  id: 'prof-1',
  name: 'Dra. Lucía Demo',
  contact: 'lucia@example.test',
  acceptsPrivateCare: true,
  isPublished: false,
  specialty: { id: 'spec-1', name: 'Clínica médica' },
  establishment: {
    id: 'est-1',
    name: 'Centro Norte',
    address: 'Av. Libertad 100',
    contact: 'norte@example.test',
    location: { id: 'loc-1', name: 'Corrientes Capital' },
    province: 'Corrientes',
  },
  coverages: [{ id: 'cov-1', name: 'Obra Social A' }],
}

const specialties = [
  { id: 'spec-1', name: 'Clínica médica' },
  { id: 'spec-2', name: 'Pediatría' },
]

const establishments = [
  {
    id: 'est-1',
    name: 'Centro Norte',
    address: 'Av. Libertad 100',
    localityId: 'loc-1',
    localityName: 'Corrientes Capital',
    province: 'Corrientes',
    phone: '3794000001',
    email: null,
  },
  {
    id: 'est-2',
    name: 'Clínica Sur',
    address: 'San Martín 250',
    localityId: 'loc-2',
    localityName: 'Resistencia',
    province: 'Chaco',
    phone: '3624000002',
    email: null,
  },
]

const coverages = [
  { id: 'cov-1', name: 'Obra Social A' },
  { id: 'cov-2', name: 'Prepaga B' },
]

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  vi.stubGlobal('scrollTo', vi.fn())
  fetchApi = vi.fn()
  vi.stubGlobal('fetch', fetchApi)
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.unstubAllGlobals()
})

const render = (path: string) =>
  act(async () => {
    root.render(
      <MemoryRouter initialEntries={[path]}>
        <App />
      </MemoryRouter>,
    )
  })

function setInputValue(element: HTMLInputElement | HTMLSelectElement, value: string) {
  const prototype =
    element instanceof HTMLSelectElement ? HTMLSelectElement.prototype : HTMLInputElement.prototype
  const setter = Object.getOwnPropertyDescriptor(prototype, 'value')?.set
  setter?.call(element, value)
  element.dispatchEvent(new Event('input', { bubbles: true }))
  element.dispatchEvent(new Event('change', { bubbles: true }))
}

function mockCatalogsAndProfile(
  profileResponse: Response | (() => Response) = () => Response.json(initialProfile),
) {
  fetchApi.mockImplementation(async (url: string, init?: RequestInit) => {
    if (url.endsWith('/api/auth/login')) {
      return Response.json({
        tokenType: 'Bearer',
        accessToken: 'prof-token',
        expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      })
    }
    if (url.endsWith('/api/auth/me')) {
      return Response.json({ userId: 'u-1', role: 'Professional', patientId: null })
    }
    if (url.endsWith('/api/professionals/me') && (!init?.method || init.method === 'GET')) {
      return typeof profileResponse === 'function' ? profileResponse() : profileResponse
    }
    if (url.endsWith('/api/directory/specialties')) return Response.json(specialties)
    if (url.endsWith('/api/directory/establishments')) return Response.json(establishments)
    if (url.endsWith('/api/directory/coverages')) return Response.json(coverages)
    return new Response(null, { status: 404 })
  })
}

async function loginAsProfessional() {
  await render('/ingresar')
  setInputValue(container.querySelector<HTMLInputElement>('input[name="email"]')!, 'prof@example.test')
  setInputValue(container.querySelector<HTMLInputElement>('input[name="password"]')!, 'contraseña segura')
  await act(async () => {
    container
      .querySelector('form')!
      .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
  })
}

describe('Editar perfil profesional (/mi-perfil)', () => {
  it('redirige a /ingresar cuando no hay sesión iniciada', async () => {
    await render('/mi-perfil')
    expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
  })

  it('muestra acceso denegado (403) sin cerrar sesión para un rol distinto de Professional', async () => {
    fetchApi
      .mockResolvedValueOnce(
        Response.json({
          tokenType: 'Bearer',
          accessToken: 'patient-token',
          expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
        }),
      )
      .mockResolvedValueOnce(Response.json({ userId: 'u-2', role: 'Patient', patientId: 'pat-1' }))

    const session = createSession()
    await session.signIn(
      { email: 'pat@example.test', password: 'contraseña segura' },
      new AbortController().signal,
    )

    await act(async () => {
      root.render(
        <MemoryRouter initialEntries={['/mi-perfil']}>
          <SessionContext.Provider value={session}>
            <EditProfessionalProfilePage />
          </SessionContext.Provider>
        </MemoryRouter>,
      )
    })

    expect(container.querySelector('h1')?.textContent).toBe('Acceso exclusivo para profesionales')
    expect(container.querySelector('[role="alert"]')?.textContent).toContain(
      'No tenés permiso para acceder a este recurso',
    )
    expect(session.current()?.role).toBe('Patient')
  })

  it('carga perfil y catálogos con Bearer token, mantiene name e isPublished en solo lectura y deshabilita otras pestañas', async () => {
    mockCatalogsAndProfile()
    await loginAsProfessional()

    expect(container.querySelector('h1')?.textContent).toBe('Dra. Lucía Demo')
    expect(container.textContent).toContain('No publicado (gestionado por administración)')
    expect(container.querySelector('input[name="name"]')).toBeNull()
    expect(container.querySelector('input[name="isPublished"]')).toBeNull()

    const getMeCall = fetchApi.mock.calls.find(
      ([url, init]) => String(url).endsWith('/api/professionals/me') && (!init?.method || init.method === 'GET'),
    )
    expect((getMeCall?.[1]?.headers as Headers).get('Authorization')).toBe('Bearer prof-token')

    const disabledTabs = [...container.querySelectorAll('nav[aria-label="Secciones del espacio profesional"] button')]
    expect(disabledTabs.map((b) => b.querySelector('span:last-child')?.textContent)).toEqual([
      'Disponibilidad (Horarios)',
      'Mi Agenda',
    ])
    expect(disabledTabs.every((b) => (b as HTMLButtonElement).disabled)).toBe(true)
  })

  it('valida en cliente que haya atención particular o al menos una cobertura antes de enviar PUT', async () => {
    mockCatalogsAndProfile()
    await loginAsProfessional()

    const privateCheckbox = container.querySelector<HTMLInputElement>('#acceptsPrivateCare')!
    const covCheckbox = container.querySelector<HTMLInputElement>('#coverage-cov-1')!

    await act(async () => {
      privateCheckbox.click()
      covCheckbox.click()
    })

    await act(async () => {
      container
        .querySelector('form')!
        .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    const alert = container.querySelector('[role="alert"]')
    expect(alert?.textContent).toContain('al menos una cobertura')
    expect(document.activeElement).toBe(alert)

    const putCalls = fetchApi.mock.calls.filter(
      ([url, init]) => String(url).endsWith('/api/professionals/me') && init?.method === 'PUT',
    )
    expect(putCalls).toHaveLength(0)
  })

  it('envía PUT /api/professionals/me con los campos permitidos y actualiza el estado con la respuesta', async () => {
    const updatedProfile: MyProfessionalProfile = {
      ...initialProfile,
      contact: 'nuevo@example.test',
      acceptsPrivateCare: false,
      isPublished: true,
      specialty: { id: 'spec-2', name: 'Pediatría' },
      establishment: {
        id: 'est-2',
        name: 'Clínica Sur',
        address: 'San Martín 250',
        contact: 'sur@example.test',
        location: { id: 'loc-2', name: 'Resistencia' },
        province: 'Chaco',
      },
      coverages: [{ id: 'cov-2', name: 'Prepaga B' }],
    }

    fetchApi.mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.endsWith('/api/auth/login')) {
        return Response.json({
          tokenType: 'Bearer',
          accessToken: 'prof-token',
          expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
        })
      }
      if (url.endsWith('/api/auth/me')) {
        return Response.json({ userId: 'u-1', role: 'Professional', patientId: null })
      }
      if (url.endsWith('/api/professionals/me') && init?.method === 'PUT') {
        return Response.json(updatedProfile, { status: 200 })
      }
      if (url.endsWith('/api/professionals/me')) return Response.json(initialProfile)
      if (url.endsWith('/api/directory/specialties')) return Response.json(specialties)
      if (url.endsWith('/api/directory/establishments')) return Response.json(establishments)
      if (url.endsWith('/api/directory/coverages')) return Response.json(coverages)
      return new Response(null, { status: 404 })
    })

    await loginAsProfessional()

    await act(async () => {
      setInputValue(container.querySelector<HTMLInputElement>('#contact')!, '  nuevo@example.test  ')
      setInputValue(container.querySelector<HTMLSelectElement>('#specialtyId')!, 'spec-2')
      setInputValue(container.querySelector<HTMLSelectElement>('#establishmentId')!, 'est-2')
      container.querySelector<HTMLInputElement>('#acceptsPrivateCare')!.click()
      container.querySelector<HTMLInputElement>('#coverage-cov-1')!.click()
      container.querySelector<HTMLInputElement>('#coverage-cov-2')!.click()
    })

    await act(async () => {
      container
        .querySelector('form')!
        .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    const putCall = fetchApi.mock.calls.find(
      ([url, init]) => String(url).endsWith('/api/professionals/me') && init?.method === 'PUT',
    )
    expect(putCall).toBeDefined()
    expect(JSON.parse(String(putCall?.[1]?.body))).toEqual({
      contact: 'nuevo@example.test',
      specialtyId: 'spec-2',
      establishmentId: 'est-2',
      acceptsPrivateCare: false,
      coverageIds: ['cov-2'],
    })

    expect(container.querySelector('[role="status"]')?.textContent).toContain('actualizado correctamente')
    expect(container.textContent).toContain('Publicado en el directorio')
    expect(container.textContent).toContain('Clínica Sur')
  })

  it('mapea errores 400 (ValidationProblemDetails) sin exponer detalles internos y maneja 401/403/404', async () => {
    // 1) 400 ValidationProblemDetails en PUT
    fetchApi.mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.endsWith('/api/auth/login')) {
        return Response.json({
          tokenType: 'Bearer',
          accessToken: 'prof-token',
          expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
        })
      }
      if (url.endsWith('/api/auth/me')) {
        return Response.json({ userId: 'u-1', role: 'Professional', patientId: null })
      }
      if (url.endsWith('/api/professionals/me') && init?.method === 'PUT') {
        return Response.json(
          { errors: { Contact: ['internal stack trace secret'] } },
          { status: 400 },
        )
      }
      if (url.endsWith('/api/professionals/me')) return Response.json(initialProfile)
      if (url.endsWith('/api/directory/specialties')) return Response.json(specialties)
      if (url.endsWith('/api/directory/establishments')) return Response.json(establishments)
      if (url.endsWith('/api/directory/coverages')) return Response.json(coverages)
      return new Response(null, { status: 404 })
    })

    await loginAsProfessional()
    await act(async () => {
      container
        .querySelector('form')!
        .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    expect(container.querySelector('#contact')?.getAttribute('aria-invalid')).toBe('true')
    expect(container.querySelector('#contact')?.getAttribute('aria-describedby')).toBe('contact-error')
    expect(container.textContent).not.toContain('internal stack trace secret')

    // 2) 401 en PUT cierra sesión y redirige a /ingresar
    fetchApi.mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.endsWith('/api/professionals/me') && init?.method === 'PUT') {
        return new Response(null, { status: 401 })
      }
      return new Response(null, { status: 404 })
    })

    await act(async () => {
      container
        .querySelector('form')!
        .dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
  })

  it('muestra estado 404 cuando el perfil profesional no existe o está inactivo', async () => {
    mockCatalogsAndProfile(() => new Response(null, { status: 404 }))
    await loginAsProfessional()
    expect(container.querySelector('[role="alert"]')?.textContent).toContain(
      'No encontramos un perfil profesional activo',
    )
  })

  it('conserva la sesión y muestra error de permisos ante 403 en GET', async () => {
    fetchApi.mockImplementation(async (url: string) => {
      if (url.endsWith('/api/auth/login')) {
        return Response.json({
          tokenType: 'Bearer',
          accessToken: 'prof-token',
          expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
        })
      }
      if (url.endsWith('/api/auth/me')) {
        return Response.json({ userId: 'u-1', role: 'Professional', patientId: null })
      }
      if (url.endsWith('/api/professionals/me')) return new Response(null, { status: 403 })
      if (url.endsWith('/api/directory/specialties')) return Response.json(specialties)
      if (url.endsWith('/api/directory/establishments')) return Response.json(establishments)
      if (url.endsWith('/api/directory/coverages')) return Response.json(coverages)
      return new Response(null, { status: 404 })
    })

    await loginAsProfessional()
    expect(container.querySelector('[role="alert"]')?.textContent).toContain(
      'No tenés permiso para acceder a este recurso.',
    )
    expect(container.querySelector('header')?.textContent).toContain('Cerrar sesión')
  })
})
