// @vitest-environment jsdom
import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { SessionContext } from '../identity/SessionContext'
import type { AuthSession } from '../identity/session'
import { PatientAppointmentsPage } from './pages/PatientAppointmentsPage'

const container = document.createElement('div')
let root: ReturnType<typeof createRoot>
async function renderPage(fetch: AuthSession['authorizedFetch']) {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  const user = { userId: 'demo', patientId: 'patient', role: 'Patient' as const }
  const session: AuthSession = { current: () => user, subscribe: () => () => {}, authorizedFetch: fetch,
    logout: vi.fn(), signIn: vi.fn(), verify: vi.fn() }
  root = createRoot(container)
  await act(async () => root.render(<SessionContext.Provider value={session}><MemoryRouter><PatientAppointmentsPage /></MemoryRouter></SessionContext.Provider>))
}
afterEach(async () => { await act(async () => root.unmount()); vi.unstubAllGlobals() })

it('permite conservar el turno y manda la cancelación solo después de confirmarla', async () => {
  const row = { id: 'turno', startsAtUtc: '2090-06-13T02:00:00Z', status: 'Confirmed', professionalName: 'Dra. Demo' }
  const fetch = vi.fn().mockResolvedValueOnce(Response.json([row]))
    .mockResolvedValueOnce(new Response(null, { status: 204 })).mockResolvedValueOnce(Response.json([{ ...row, status: 'Cancelled' }]))
  await renderPage(fetch)
  expect(container.textContent).toContain('23:00')
  async function click(label: string) {
    const button = Array.from(container.querySelectorAll('button')).find(b => b.textContent === label)
    expect(button).toBeDefined()
    await act(async () => button!.click())
  }
  await click('Cancelar turno')
  await click('Conservar turno')
  expect(fetch).toHaveBeenCalledTimes(1)
  await click('Cancelar turno')
  await click('Confirmar cancelación')
  expect(fetch.mock.calls[1]).toEqual(['/api/appointments/me/turno/cancel', { method: 'POST' }])
  expect(container.textContent).toContain('Cancelado')
  expect(container.textContent).not.toContain('Cancelar turno')
})

it('muestra Atendido y Ausente sin ofrecer cancelación', async () => {
  const row = { startsAtUtc: '2020-07-10T14:00:00Z', professionalName: 'Dra. Demo' }
  await renderPage(vi.fn().mockResolvedValue(Response.json([
    { ...row, id: 'completed', status: 'Completed' },
    { ...row, id: 'absent', status: 'NoShow' },
  ])))
  expect(container.textContent).toContain('Atendido')
  expect(container.textContent).toContain('Ausente')
  expect(container.textContent).not.toContain('Cancelar turno')
})
