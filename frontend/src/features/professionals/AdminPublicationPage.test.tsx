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
