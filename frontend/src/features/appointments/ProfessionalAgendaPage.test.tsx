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

it('muestra la hora argentina y recarga los estados y el día vacío', async () => {
  const row = { id: 'turno', startsAtUtc: '2030-06-13T02:00:00Z', status: 'Confirmed', patientName: 'Paciente Demo' }
  const fetch = vi.fn().mockResolvedValueOnce(Response.json([row]))
    .mockResolvedValueOnce(Response.json([{ ...row, status: 'Cancelled' }])).mockResolvedValueOnce(Response.json([]))
  await renderPage(fetch)
  expect(container.textContent).toContain('23:00')
  expect(container.textContent).toContain('Paciente Demo · Confirmado')
  await act(async () => container.querySelector('button')!.click())
  expect(container.textContent).toContain('Cancelado')
  const input = container.querySelector('input')!
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, '2030-06-15')
    input.dispatchEvent(new Event('change', { bubbles: true }))
  })
  expect(fetch.mock.lastCall?.[0]).toBe('/api/appointments/me/agenda?date=2030-06-15')
  expect(container.textContent).toContain('No tenés turnos para este día.')
})
