// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { AdminLayout } from '../../admin/AdminLayout'
import { SessionContext } from '../../identity/SessionContext'
import type { CurrentUser } from '../../identity/api'
import type { AuthSession } from '../../identity/session'
import { AdminCatalogPage } from './AdminCatalogPage'

let root: Root
let view: HTMLElement
const empty = { specialties: [], localities: [], coverages: [], establishments: [] }
const request = vi.fn<AuthSession['authorizedFetch']>()

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  view = document.createElement('div')
  document.body.append(view)
  root = createRoot(view)
  request.mockReset()
})
afterEach(async () => {
  await act(async () => root.unmount())
  view.remove()
  vi.unstubAllGlobals()
})

async function render(role: CurrentUser['role'] | null = 'Admin') {
  const user = role ? { role, userId: 'cuenta-demo', patientId: null } : null
  const session: AuthSession = { current: () => user, subscribe: () => () => {}, authorizedFetch: request,
    signIn: vi.fn(), logout: vi.fn(), verify: vi.fn() }
  await act(async () => root.render(<SessionContext.Provider value={session}>
    <MemoryRouter initialEntries={['/admin/catalogos']}>
      <Routes>
        <Route path="/admin" element={<AdminLayout />}>
          <Route path="catalogos" element={<AdminCatalogPage />} />
        </Route>
        <Route path="/ingresar" element={<h1>Ingresar</h1>} />
      </Routes>
    </MemoryRouter>
  </SessionContext.Provider>))
}

async function click(label: string) {
  const button = [...view.querySelectorAll('button')].find(b => b.textContent === label)
  expect(button).toBeDefined()
  await act(async () => button!.click())
}

it.each(['Patient', 'Professional', null] as const)('protege la ruta para %s sin consultar el catálogo', async role => {
  await render(role)
  expect(view.textContent).toContain(role ? 'Necesitás una cuenta de administración' : 'Ingresar')
  expect(request).not.toHaveBeenCalled()
})

it('carga, muestra un error recuperable y ofrece el alta cuando el catálogo está vacío', async () => {
  let finish!: (r: Response) => void
  request.mockImplementationOnce(() => new Promise(resolve => { finish = resolve }))
  await render()
  expect(view.textContent).toContain('Cargando catálogos')
  await act(async () => finish(new Response(null, { status: 503 })))
  expect(view.querySelector('[role=alert]')?.textContent).toContain('No pudimos cargar')
  request.mockResolvedValueOnce(Response.json(empty))
  await click('Reintentar')
  expect(view.textContent).toContain('No hay registros')
  await click('Agregar registro')
  expect(view.querySelector('form input')?.getAttribute('maxlength')).toBe('100')
})

it('preserva la edición ante duplicado, guarda, actualiza y permite desactivar y reactivar', async () => {
  const row = { id: 'id-demo', name: 'Catálogo demo', isActive: true }
  request.mockResolvedValueOnce(Response.json({ ...empty, specialties: [row] }))
  await render()
  await click('Editar')
  const input = view.querySelector('form input') as HTMLInputElement
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, 'Nueva especialidad')
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
  request.mockResolvedValueOnce(new Response(null, { status: 409 }))
  await click('Guardar')
  expect(view.querySelector('[role=alert]')?.textContent).toContain('Ya existe')
  expect(input.value).toBe('Nueva especialidad')
  const saved = { ...row, name: input.value }
  request.mockResolvedValueOnce(Response.json({ id: row.id })).mockResolvedValueOnce(Response.json({ ...empty, specialties: [saved] }))
  await click('Guardar')
  expect(request).toHaveBeenCalledWith('/api/admin/directory/specialties/id-demo', expect.objectContaining({
    method: 'PUT', body: JSON.stringify({ name: 'Nueva especialidad' }),
  }), expect.any(AbortSignal))
  expect(view.querySelector('form')).toBeNull()
  expect(view.querySelector('li')?.textContent).toContain(saved.name)
  const confirm = vi.fn().mockReturnValueOnce(false).mockReturnValue(true)
  vi.stubGlobal('confirm', confirm)
  const calls = request.mock.calls.length
  await click('Desactivar')
  expect(confirm).toHaveBeenCalledWith(expect.stringContaining(saved.name))
  expect(request).toHaveBeenCalledTimes(calls)
  for (const active of [false, true]) {
    request.mockResolvedValueOnce(Response.json({ id: row.id })).mockResolvedValueOnce(
      Response.json({ ...empty, specialties: [{ ...saved, isActive: active }] }))
    await click(active ? 'Reactivar' : 'Desactivar')
    expect(request).toHaveBeenCalledWith('/api/admin/directory/specialties/id-demo/status', expect.objectContaining({
      method: 'PATCH', body: JSON.stringify({ isActive: active }),
    }), expect.any(AbortSignal))
    expect(view.textContent).toContain(active ? 'Activo' : 'Inactivo')
  }
})

it('el formulario de establecimientos ofrece solo localidades activas para nuevas altas', async () => {
  const localities = [
    { id: 'one', name: 'Activa', province: 'Chaco', isActive: true },
    { id: 'two', name: 'Inactiva', province: 'Corrientes', isActive: false },
  ]
  request.mockResolvedValueOnce(Response.json({ ...empty, localities }))
  await render()
  await click('Establecimientos')
  await click('Agregar registro')
  expect([...view.querySelectorAll('option')].map(o => o.value)).toEqual(['', 'one'])
  expect(view.querySelector('input[type=tel]')).not.toBeNull()
  expect(view.querySelector('input[type=email]')).not.toBeNull()
})

it('el Admin puede declarar la guardia de 24 hs de un establecimiento y se envía al guardar', async () => {
  const locality = { id: 'loc-1', name: 'Activa', province: 'Chaco', isActive: true }
  const center = { id: 'est-1', name: 'Centro demo', address: 'Calle 1', phone: '123', email: null,
    localityId: 'loc-1', isActive: true, hasEmergency24h: false }
  request.mockResolvedValueOnce(Response.json({ ...empty, localities: [locality], establishments: [center] }))
  await render()
  await click('Establecimientos')
  await click('Editar')
  const checkbox = view.querySelector('input[type=checkbox]') as HTMLInputElement
  expect(checkbox.checked).toBe(false)
  await act(async () => checkbox.click())
  request.mockResolvedValueOnce(Response.json({ id: center.id })).mockResolvedValueOnce(
    Response.json({ ...empty, localities: [locality], establishments: [{ ...center, hasEmergency24h: true }] }))
  await click('Guardar')
  expect(request).toHaveBeenCalledWith('/api/admin/directory/establishments/est-1', expect.objectContaining({
    method: 'PUT',
    body: JSON.stringify({ name: 'Centro demo', address: 'Calle 1', phone: '123', email: null,
      localityId: 'loc-1', hasEmergency24h: true }),
  }), expect.any(AbortSignal))
  expect(view.textContent).toContain('Declara guardia de 24 hs')
})
it('edita dentro de la fila y devuelve el foco sin guardar al cancelar', async () => {
  request.mockResolvedValueOnce(Response.json({ ...empty, specialties: [{ id: 'demo', name: 'Demo', isActive: true }] }))
  await render()
  await click('Editar')
  expect(document.activeElement).toBe(view.querySelector('li form input'))
  await click('Cancelar')
  expect(document.activeElement?.textContent).toBe('Editar')
  expect(request).toHaveBeenCalledTimes(1)
})

it('conserva la fila seleccionada aunque el servidor reordene por nombre', async () => {
  const rows = Array.from({ length: 30 }, (_, i) => ({ id: String(i), name: 'Especialidad ' + i, isActive: true }))
  request.mockResolvedValueOnce(Response.json({ ...empty, specialties: rows }))
  await render()
  const button = view.querySelector<HTMLButtonElement>('li:last-child button')!
  await act(async () => button.click())
  const input = view.querySelector('li:last-child input') as HTMLInputElement
  expect(input.value).toBe(rows[29].name)
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, 'ABC')
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
  request.mockResolvedValueOnce(Response.json({ id: '29' })).mockResolvedValueOnce(
    Response.json({ ...empty, specialties: [{ ...rows[29], name: 'ABC' }, ...rows.slice(0, 29)] }))
  await click('Guardar')
  expect(document.activeElement).toBe(button)
  expect(view.querySelector('li:last-child strong')?.textContent).toBe('ABC')
})
