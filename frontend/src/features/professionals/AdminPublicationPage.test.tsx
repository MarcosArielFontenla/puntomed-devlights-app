// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AdminLayout } from '../admin/AdminLayout'
import { SessionContext } from '../identity/SessionContext'
import type { CurrentUser } from '../identity/api'
import type { AuthSession } from '../identity/session'
import { AdminPublicationPage } from './pages/AdminPublicationPage'

const admin: CurrentUser = { userId: 'admin-demo', role: 'Admin', patientId: null }
const draft = {
  id: 'demo-profile', name: 'Ana Demo', isActive: true, isPublished: false,
  specialty: { id: 's', name: 'Pediatría' }, establishment: { id: 'e', name: 'Centro Demo' },
}
let root: Root
let container: HTMLDivElement
let view = 0
const request = vi.fn<AuthSession['authorizedFetch']>()

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  request.mockReset()
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.unstubAllGlobals()
})

async function render(user: CurrentUser | null = admin) {
  const session: AuthSession = {
    subscribe: () => () => {}, current: () => user, logout: vi.fn(), signIn: vi.fn(),
    verify: vi.fn(), authorizedFetch: request,
  }
  await act(async () => root.render(
    <SessionContext.Provider value={session}>
      <MemoryRouter key={++view} initialEntries={['/admin/profesionales']}>
        <Routes>
          <Route path="/admin" element={<AdminLayout />}>
            <Route path="profesionales" element={<AdminPublicationPage />} />
          </Route>
          <Route path="/ingresar" element={<p>Ingresar</p>} />
        </Routes>
      </MemoryRouter>
    </SessionContext.Provider>,
  ))
}

function button(label: string) {
  const element = Array.from(container.querySelectorAll('button')).find(b => b.textContent === label)
  if (!element) throw new Error('Botón ausente: ' + label)
  return element
}

describe('publicación administrativa', () => {
  it('conecta el listado, la confirmación de ambas transiciones y la recarga', async () => {
    let published = false
    request.mockImplementation(async (path, init) => {
      if (init?.method === 'PATCH') {
        expect(path).toBe('/api/admin/professionals/demo-profile/publication')
        published = JSON.parse(String(init.body)).isPublished
        return new Response(null, { status: 204 })
      }
      expect(path).toBe('/api/admin/professionals')
      return Response.json([{ ...draft, isPublished: published }])
    })
    await render()
    expect(container.textContent).toContain('Pediatría · Centro Demo')
    await act(async () => button('Publicar').click())
    await act(async () => button('Cancelar').click())
    expect(request).toHaveBeenCalledTimes(1)
    await act(async () => button('Publicar').click())
    await act(async () => button('Confirmar').click())
    expect(container.textContent).toContain('Ana Demo quedó publicado.')
    await render()
    expect(button('Despublicar')).toBeDefined()
    await act(async () => button('Despublicar').click())
    await act(async () => button('Confirmar').click())
    expect(container.textContent).toContain('Ana Demo dejó de estar publicado.')
    await render()
    expect(button('Publicar')).toBeDefined()
  })

  it('informa errores de referencias y permite cancelar sin cambiar el estado', async () => {
    request.mockResolvedValueOnce(Response.json([draft]))
      .mockResolvedValueOnce(Response.json({ detail: 'Revisá las coberturas activas.' }, { status: 409 }))
    await render()
    await act(async () => button('Publicar').click())
    await act(async () => button('Confirmar').click())
    expect(container.querySelector('[role="alert"]')?.textContent).toContain('Revisá las coberturas activas.')
    expect(container.textContent).toContain('Sin publicar')
    await act(async () => button('Cancelar').click())
    expect(button('Publicar')).toBeDefined()
  })

  it('permite recuperar el listado después de un error y muestra el estado vacío', async () => {
    request.mockResolvedValueOnce(new Response(null, { status: 500 })).mockResolvedValueOnce(Response.json([]))
    await render()
    expect(container.querySelector('[role="alert"]')).not.toBeNull()
    await act(async () => button('Actualizar listado').click())
    expect(container.textContent).toContain('Todavía no hay perfiles profesionales.')
  })

  it.each(['Professional', 'Patient'] as const)('impide leer la sección al rol %s', async role => {
    await render({ ...admin, role })
    expect(container.querySelector('[role="alert"]')?.textContent).toContain('administración')
    expect(request).not.toHaveBeenCalled()
  })

  it('envía al visitante sin sesión al login', async () => {
    await render(null)
    expect(container.textContent).toBe('Ingresar')
    expect(request).not.toHaveBeenCalled()
  })
})

it('permite cancelar, valida las modalidades y recupera un alta duplicada conservando los campos públicos', async () => {
  const options = [{ id: 'demo', name: 'Demo' }]
  vi.stubGlobal('fetch', vi.fn(async () => Response.json(options)))
  let finish!: (response: Response) => void
  let created = false
  let posts = 0
  request.mockImplementation(async (_, init) => {
    if (init?.method !== 'POST') return Response.json(created ? [draft] : [])
    posts++
    if (posts === 1) return Response.json({ detail: 'Correo ocupado' }, { status: 409 })
    return new Promise<Response>(resolve => { finish = resolve })
  })
  await render()
  await act(async () => button('Crear profesional').click())
  await act(async () => button('Cancelar alta').click())
  expect(posts).toBe(0)
  await act(async () => button('Crear profesional').click())
  const form = container.querySelector('form')!
  const input = (name: string) => form.elements.namedItem(name) as HTMLInputElement
  const submit = () => form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
  input('name').value = draft.name
  input('email').value = 'demo@example.test'
  input('registrationNumber').value = 'QA-123'
  input('jurisdiction').value = 'Corrientes'
  input('contact').value = 'Consultorio ficticio'
  input('specialtyId').value = 'demo'
  input('establishmentId').value = 'demo'
  const secret = crypto.randomUUID()
  input('password').value = secret
  await act(async () => { submit() })
  expect(container.textContent).toContain('contraseñas deben coincidir')
  input('confirmation').value = secret
  await act(async () => { submit() })
  expect(container.textContent).toContain('Seleccioná una cobertura')
  expect(posts).toBe(0)
  input('acceptsPrivateCare').checked = true
  await act(async () => { submit() })
  expect(container.textContent).toContain('Correo ocupado')
  expect(input('contact').value).toBe('Consultorio ficticio')
  expect(input('password').value).toBe('')
  input('password').value = input('confirmation').value = secret
  await act(async () => { submit(); submit() })
  expect(posts).toBe(2)
  created = true
  await act(async () => finish(Response.json(draft, { status: 201 })))
  expect(container.querySelector('input[name=email]')).toBeNull()
  expect(container.textContent).toContain('se creó sin publicar')
  expect(container.querySelectorAll('li h3')).toHaveLength(1)
})
