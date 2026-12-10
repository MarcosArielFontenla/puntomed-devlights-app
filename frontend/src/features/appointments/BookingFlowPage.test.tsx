// @vitest-environment jsdom

import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { SessionContext } from '../identity/SessionContext'
import type { CurrentUser } from '../identity/api'
import type { AuthSession } from '../identity/session'
import type { PublicAvailability, PublicProfessionalProfile } from '../professionals/types'
import { BookingFlowContent, BookingFlowPage } from './pages/BookingFlowPage'

let container: HTMLDivElement
let root: Root

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  vi.stubGlobal('scrollTo', vi.fn())
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.unstubAllGlobals()
})

const sampleProfile: PublicProfessionalProfile = {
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
  coverages: [{ id: 'coverage-1', name: 'OSDE' }],
}

const sampleAvailability: PublicAvailability = {
  professionalId: sampleProfile.id,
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
          startsAtUtc: '2026-12-08T19:00:00Z',
          endsAtUtc: '2026-12-08T19:30:00Z',
          localStartTime: '16:00',
          localEndTime: '16:30',
        },
      ],
    },
  ],
}

function createFakeSession(user: CurrentUser | null): AuthSession {
  return {
    subscribe: () => () => {},
    current: () => user,
    logout: vi.fn(),
    signIn: vi.fn(),
    verify: vi.fn(),
    authorizedFetch: vi.fn(),
  }
}

describe('BookingFlowPage', () => {
  it('redirige a /ingresar conservando returnTo cuando no hay sesión', async () => {
    const fakeSession = createFakeSession(null)
    await act(async () => {
      root.render(
        <SessionContext.Provider value={fakeSession}>
          <MemoryRouter initialEntries={[`/reservar?professionalId=${sampleProfile.id}&startsAt=2026-12-08T12:00:00Z`]}>
            <Routes>
              <Route path="/reservar" element={<BookingFlowPage />} />
              <Route path="/ingresar" element={<div data-testid="login-page">Login</div>} />
            </Routes>
          </MemoryRouter>
        </SessionContext.Provider>,
      )
    })

    expect(container.querySelector('[data-testid="login-page"]')).not.toBeNull()
  })

  it('muestra acceso restringido cuando la cuenta autenticada no es Paciente', async () => {
    const fakeSession = createFakeSession({
      userId: 'user-1',
      role: 'Professional',
      patientId: null,
    })

    await act(async () => {
      root.render(
        <SessionContext.Provider value={fakeSession}>
          <MemoryRouter initialEntries={[`/reservar?professionalId=${sampleProfile.id}`]}>
            <Routes>
              <Route path="/reservar" element={<BookingFlowPage />} />
            </Routes>
          </MemoryRouter>
        </SessionContext.Provider>,
      )
    })

    expect(container.textContent).toContain('Acceso restringido')
    expect(container.textContent).toContain('cuenta de paciente')
    expect(container.textContent).toContain('Reserva de turno')
    expect(container.querySelector(`header a[href="/profesionales/${sampleProfile.id}"]`)?.textContent).toContain('Volver')
    expect(container.querySelector('a[href="/mi-perfil"]')).not.toBeNull()
  })

  it('renderiza Pasos 1 y 2 con disponibilidad real y Paso 3 preseleccionado desde URL', async () => {
    await act(async () => {
      root.render(
        <MemoryRouter>
          <BookingFlowContent
            session={createFakeSession(null)}
            profile={sampleProfile}
            availability={sampleAvailability}
            initialStartsAt="2026-12-08T12:00:00Z"
          />
        </MemoryRouter>,
      )
    })

    // Con initialStartsAt válido arranca en Paso 3 (Revisar)
    expect(container.textContent).toContain('3. Revisá los datos de tu turno')
    expect(container.textContent).toContain('Dra. Ana Ejemplo')
    expect(container.textContent).toContain('09:00 – 09:30 hs')

    // Volver al Paso 2 para verificar división Turno mañana / Turno tarde
    const changeTimeButton = [...container.querySelectorAll('button')].find((b) =>
      b.textContent?.includes('Cambiar horario'),
    )!
    await act(async () => changeTimeButton.click())

    expect(container.textContent).toContain('2. Elegí un horario disponible')
    expect(container.textContent).toContain('Turno mañana')
    expect(container.textContent).toContain('09:00')
    expect(container.textContent).toContain('Turno tarde')
    expect(container.textContent).toContain('16:00')

    // Volver al Paso 1 para verificar días libres reales
    const changeDateButton = [...container.querySelectorAll('button')].find((b) =>
      b.textContent?.includes('Cambiar fecha'),
    )!
    await act(async () => changeDateButton.click())

    expect(container.textContent).toContain('1. Elegí una fecha disponible')
    expect(container.textContent).toContain('2 turnos libres')
    expect(container.textContent).not.toContain('Volver a Profesionales')
  })

  it('muestra el código de reserva solo después de que la API confirma', async () => {
    const session = createFakeSession(null)
    let finish!: (response: Response) => void
    vi.mocked(session.authorizedFetch).mockReturnValue(new Promise(resolve => { finish = resolve }))
    await act(async () => {
      root.render(
        <MemoryRouter>
          <BookingFlowContent
            session={session}
            profile={sampleProfile}
            availability={sampleAvailability}
            initialStartsAt="2026-12-08T12:00:00Z"
          />
        </MemoryRouter>,
      )
    })

    const confirm = [...container.querySelectorAll('button')].find((b) => b.textContent?.includes('Confirmar turno'))!
    await act(async () => confirm.click())
    expect(confirm.disabled).toBe(true)
    expect(container.textContent).not.toContain('Turno confirmado')
    expect(session.authorizedFetch).toHaveBeenCalledWith('/api/appointments', expect.objectContaining({
      method: 'POST',
      body: JSON.stringify({ professionalId: sampleProfile.id, startsAtUtc: '2026-12-08T12:00:00Z' }),
    }))
    await act(async () => finish(Response.json({ id: 'turno-demo' }, { status: 201 })))
    expect(container.textContent).toContain('Turno confirmado')
    expect(container.textContent).toContain('turno-demo')
  })

  it('avisa al regresar del login si el horario elegido ya no figura', async () => {
    await act(async () => root.render(
      <MemoryRouter><BookingFlowContent profile={sampleProfile} session={createFakeSession(null)}
        availability={sampleAvailability} initialStartsAt="2026-12-08T13:00:00Z" /></MemoryRouter>,
    ))
    expect(container.querySelector('[role="alert"]')?.textContent).toContain('ya no está disponible')
    expect(container.textContent).toContain('1. Elegí una fecha')
  })

  it('ante un conflicto vuelve a consultar y ofrece los horarios restantes', async () => {
    const session = createFakeSession(null)
    vi.mocked(session.authorizedFetch).mockResolvedValue(new Response(null, { status: 409 }))
    const day = sampleAvailability.days[0]
    const fetch = vi.fn().mockResolvedValue(Response.json({
      ...sampleAvailability, days: [{ ...day, slots: [day.slots[1]] }],
    }))
    vi.stubGlobal('fetch', fetch)
    await act(async () => root.render(
      <MemoryRouter><BookingFlowContent profile={sampleProfile} session={session}
        availability={sampleAvailability} initialStartsAt={day.slots[0].startsAtUtc} /></MemoryRouter>,
    ))
    const button = (label: string) => [...container.querySelectorAll('button')].find(b => b.textContent?.includes(label))!
    await act(async () => button('Confirmar turno').click())
    expect(fetch).toHaveBeenCalledOnce()
    expect(container.querySelector('[role="alert"]')?.textContent).toContain('ya no está disponible')
    await act(async () => button('Continuar a horario').click())
    expect(button('09:00')).toBeUndefined()
    expect(button('16:00')).toBeDefined()
    expect(container.textContent).not.toContain('Turno confirmado')
  })
})
