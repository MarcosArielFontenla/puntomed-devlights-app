// @vitest-environment jsdom
import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { SessionContext } from '../identity/SessionContext'
import type { AuthSession } from '../identity/session'
import { ProfessionalAgendaPage } from './pages/ProfessionalAgendaPage'

const container = document.createElement('div')
let root: ReturnType<typeof createRoot>
async function renderPage(fetch: AuthSession['authorizedFetch']) {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  const user = { userId: 'demo', patientId: null, role: 'Professional' as const }
  const session: AuthSession = { current: () => user, subscribe: () => () => {}, authorizedFetch: fetch,
    logout: vi.fn(), signIn: vi.fn(), verify: vi.fn() }
  root = createRoot(container)
  await act(async () => root.render(<SessionContext.Provider value={session}><MemoryRouter><ProfessionalAgendaPage /></MemoryRouter></SessionContext.Provider>))
}
afterEach(async () => { await act(async () => root.unmount()); vi.unstubAllGlobals() })

// La página consulta la agenda y los totales: se responde según la URL y no según el orden de las llamadas.
function routed(agenda: unknown[], totals: unknown[]) {
  let agendaCalls = 0
  let totalsCalls = 0
  return vi.fn(async (path: string) => {
    if (path.startsWith('/api/appointments/me/agenda/totals')) return responseFor(totals, totalsCalls++)
    return responseFor(agenda, agendaCalls++)
  })
}
function responseFor(items: unknown[], index: number) {
  const item = items[Math.min(index, items.length - 1)]
  return item instanceof Response ? item.clone() : Response.json(item)
}

it('muestra la hora argentina y recarga los estados y el día vacío', async () => {
  const row = { id: 'turno', startsAtUtc: '2030-06-13T02:00:00Z', status: 'Confirmed', patientName: 'Paciente Demo' }
  const fetch = routed(
    [[row], [{ ...row, status: 'Cancelled' }], []],
    [{ confirmed: 1, cancelled: 0 }, { confirmed: 0, cancelled: 1 }, { confirmed: 0, cancelled: 0 }])
  await renderPage(fetch)
  expect(container.textContent).toContain('23:00')
  expect(container.textContent).toContain('Paciente Demo · Confirmado')
  expect(container.textContent).toContain('Confirmados: 1')
  expect(container.textContent).toContain('Cancelados: 0')
  await act(async () => container.querySelector('button')!.click())
  expect(container.textContent).toContain('Cancelado')
  expect(container.textContent).toContain('Confirmados: 0')
  expect(container.textContent).toContain('Cancelados: 1')
  const input = container.querySelector('input')!
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, '2030-06-15')
    input.dispatchEvent(new Event('change', { bubbles: true }))
  })
  expect(fetch).toHaveBeenCalledWith('/api/appointments/me/agenda?date=2030-06-15', {}, expect.any(AbortSignal))
  expect(fetch).toHaveBeenCalledWith('/api/appointments/me/agenda/totals?date=2030-06-15', {}, expect.any(AbortSignal))
  expect(container.textContent).toContain('No tenés turnos para este día.')
  // Un día vacío muestra ceros
  expect(container.textContent).toContain('Confirmados: 0')
  expect(container.textContent).toContain('Cancelados: 0')
})

it('si fallan los totales avisa sin ocultar la agenda y no inventa cifras', async () => {
  const row = { id: 'turno', startsAtUtc: '2030-06-13T02:00:00Z', status: 'Confirmed', patientName: 'Paciente Demo' }
  await renderPage(routed([[row]], [new Response(null, { status: 500 })]))
  expect(container.textContent).toContain('No pudimos cargar los totales.')
  expect(container.textContent).not.toContain('Confirmados:')
  expect(container.textContent).toContain('Paciente Demo · Confirmado')
})

it('descarta una respuesta de totales con formato inesperado', async () => {
  await renderPage(routed([[]], [{ confirmed: -1, cancelled: 'x' }]))
  expect(container.textContent).toContain('No pudimos cargar los totales.')
})