// @vitest-environment jsdom

import { StrictMode, act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, useLocation } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { App } from '../../app/App'

let container: HTMLDivElement
let root: Root
let fetchApi: ReturnType<typeof vi.fn>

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
  sessionStorage.clear()
  container.remove()
  vi.unstubAllGlobals()
  vi.useRealTimers()
})

const render = (path: string) => act(async () => {
  root.render(<MemoryRouter initialEntries={[path]}><App /></MemoryRouter>)
})

function input(name: string, value?: string) {
  const element = container.querySelector<HTMLInputElement>(`input[name="${name}"]`)!
  if (value !== undefined) element.value = value
  return element
}

const submit = () => act(async () => {
  container.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
})

function fillRegistration() {
  input('displayName', '  Ana Méndez ')
  input('email', 'ana@example.test')
  input('password', ' contraseña ficticia ')
}

function LocationProbe() {
  const { pathname, search } = useLocation()
  return <output>{pathname}{search}</output>
}

describe('Identity forms and navigation', () => {
  it('keeps a protected URL and waits for the current role under Strict Mode', async () => {
    const path = '/admin/catalogos?demo=1'
    const requests: Array<(response: Response) => void> = []
    sessionStorage.setItem('puntomed.identity.session', JSON.stringify({
      token: 'fictional.header.signature', expiresAt: Date.now() + 15000, role: 'Patient',
    }))
    fetchApi.mockImplementation((url: string) => url.endsWith('/api/auth/me')
      ? new Promise<Response>((resolve) => requests.push(resolve))
      : Promise.resolve(Response.json([])))

    await act(async () => {
      root.render(<StrictMode><MemoryRouter initialEntries={[path]}><App /><LocationProbe /></MemoryRouter></StrictMode>)
    })
    expect(container.querySelector('output')?.textContent).toBe(path)
    expect(container.textContent).toContain('Verificando tu sesión')
    expect(container.querySelector('main h1')).toBeNull()
    expect(requests).toHaveLength(2)

    await act(async () => {
      requests[0](Response.json({ userId: 'old', role: 'Patient', patientId: 'patient' }))
      requests[1](Response.json({ userId: 'current', role: 'Admin', patientId: null }))
    })
    expect(container.querySelector('output')?.textContent).toBe(path)
    expect(container.querySelector('main h1')?.textContent).toBe('Administración')
  })

  it('allows logout while a protected route is waiting for /me', async () => {
    const key = 'puntomed.identity.session'
    sessionStorage.setItem(key, JSON.stringify({
      token: 'fictional.header.signature', expiresAt: Date.now() + 15000,
    }))
    let respond!: (response: Response) => void
    fetchApi.mockImplementationOnce(() => new Promise<Response>((resolve) => { respond = resolve }))

    await render('/admin/catalogos')
    const logout = [...container.querySelectorAll('button')]
      .find((button) => button.textContent === 'Cerrar sesión')
    expect(logout).toBeDefined()
    await act(async () => logout?.click())
    await act(async () => respond(Response.json({ userId: 'admin', role: 'Admin', patientId: null })))
    expect(sessionStorage.getItem(key)).toBeNull()
    expect(container.querySelector('input[name=email]')).not.toBeNull()
    expect(container.querySelector('main h1')?.textContent).not.toBe('Administración')
  })

  it('labels registration inputs and associates validation errors', async () => {
    await render('/registro')
    expect(container.querySelector('h1')?.textContent).toBe('Crear cuenta de paciente')
    expect(input('displayName').labels?.[0].textContent).toBe('Nombre')
    expect(input('email').labels?.[0].textContent).toBe('Correo electrónico')
    expect(input('password').labels?.[0].textContent).toBe('Contraseña')
    expect(input('password').getAttribute('autocomplete')).toBe('new-password')
    await submit()
    expect(fetchApi).not.toHaveBeenCalled()
    expect(input('email').getAttribute('aria-invalid')).toBe('true')
    expect(input('email').getAttribute('aria-describedby')).toBe('email-error')
    expect(document.activeElement?.getAttribute('role')).toBe('alert')
  })

  it('registers only allowed fields and navigates to login without authenticating', async () => {
    fetchApi.mockResolvedValueOnce(new Response(null, { status: 201 }))
    await render('/registro')
    fillRegistration()
    await submit()
    expect(fetchApi).toHaveBeenCalledTimes(1)
    expect(fetchApi.mock.calls[0][0]).toMatch(/\/api\/auth\/register$/)
    expect(JSON.parse(fetchApi.mock.calls[0][1].body)).toEqual({
      displayName: 'Ana Méndez', email: 'ana@example.test', password: ' contraseña ficticia ',
    })
    expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
    expect(container.querySelector('[role="status"]')?.textContent).toBe('Tu cuenta se creó. Ya podés ingresar.')
  })

  it('suppresses duplicate registration while the request is pending', async () => {
    let complete!: (response: Response) => void
    fetchApi.mockImplementationOnce(() => new Promise<Response>((resolve) => { complete = resolve }))
    await render('/registro')
    fillRegistration()
    await submit()
    await submit()
    expect(fetchApi).toHaveBeenCalledTimes(1)
    expect(container.querySelector('form')?.getAttribute('aria-busy')).toBe('true')
    await act(async () => { complete(new Response(null, { status: 201 })) })
    expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
  })

  it.each([400, 409, 413, 429, 503])('shows safe registration feedback for %i', async (status) => {
    fetchApi.mockResolvedValueOnce(Response.json(
      { errors: { email: ['secret payload'] } },
      { status, headers: { 'Retry-After': '30' } },
    ))
    await render('/registro')
    fillRegistration()
    await submit()
    expect(container.querySelector('[role="alert"]')?.textContent).toBeTruthy()
    expect(container.textContent).not.toContain('secret payload')
    expect(input('email').getAttribute('aria-invalid')).toBe([400, 409].includes(status) ? 'true' : null)
    if (status === 429) {
      await submit()
      expect(fetchApi).toHaveBeenCalledTimes(1)
      expect(container.querySelector<HTMLButtonElement>('button[type="submit"]')?.disabled).toBe(true)
    }
  })

  it.each([
    ['0', 0],
    ['Wed, 01 Jan 2025 00:00:00 GMT', 0],
    ['1', 1000],
    ['Fri, 03 Jan 2025 00:00:01 GMT', 1000],
    [null, 60000],
    ['invalid', 60000],
  ] as const)('handles Retry-After %s with a %i ms wait', async (retryAfter, waitMs) => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] })
    vi.setSystemTime(new Date('2025-01-03T00:00:00Z'))
    fetchApi.mockResolvedValueOnce(new Response(null, {
      status: 429,
      headers: retryAfter === null ? {} : { 'Retry-After': retryAfter },
    }))
    await render('/ingresar')
    input('email', 'ana@example.test')
    input('password', 'incorrecta')
    await submit()
    const button = container.querySelector<HTMLButtonElement>('button[type="submit"]')!
    if (waitMs > 0) {
      await act(async () => { vi.advanceTimersByTime(waitMs - 1) })
      expect(button.disabled).toBe(true)
      await submit()
      expect(fetchApi).toHaveBeenCalledTimes(1)
      await act(async () => { vi.advanceTimersByTime(1) })
    }
    expect(button.disabled).toBe(false)
  })

  it.each([400, 401, 413, 429, 503, 0])('shows safe login feedback for %i', async (status) => {
    if (status) fetchApi.mockResolvedValueOnce(Response.json({ title: 'private diagnostic' }, { status }))
    else fetchApi.mockRejectedValueOnce(new Error('private diagnostic'))
    if (status !== 429) {
      fetchApi.mockResolvedValueOnce(new Response(null, { status: 401 }))
    }
    await render('/ingresar')
    input('email', 'ana@example.test')
    input('password', 'incorrecta')
    await submit()
    const alert = container.querySelector('[role="alert"]')?.textContent
    expect(alert).toBeTruthy()
    expect(alert).not.toContain('private diagnostic')
    if (status !== 429) {
      const button = container.querySelector<HTMLButtonElement>('button[type="submit"]')!
      expect(button.disabled).toBe(false)
      await submit()
      expect(fetchApi).toHaveBeenCalledTimes(2)
    }
    if (status === 401) expect(alert).toBe('El correo o la contraseña no son válidos.')
  })

  it.each([
    ['Professional', 'Mi perfil profesional', '/mi-perfil'],
    ['Admin', 'Administración', '/admin'],
  ])('uses the %s destination and exposes logout in desktop and mobile navigation', async (role, label, destination) => {
    fetchApi.mockResolvedValueOnce(Response.json({
      tokenType: 'Bearer', accessToken: 'fictional-token', expiresAtUtc: new Date(Date.now() + 60000).toISOString(),
    })).mockResolvedValueOnce(Response.json({ userId: 'user', role, patientId: null }))
      .mockImplementation(async (url: string) => Response.json(url.endsWith('/health') ? { status: 'ok' } : []))
    await render('/ingresar')
    input('email', 'ana@example.test')
    input('password', 'contraseña')
    await submit()
    const desktop = [...container.querySelectorAll('header a')].find((link) => link.textContent === label)
    expect(desktop?.getAttribute('href')).toBe(destination)
    expect(input('password')).toBeNull()
    const toggle = container.querySelector<HTMLButtonElement>('button[aria-label="Abrir menú"]')!
    await act(async () => toggle.click())
    const menu = container.querySelector('nav[aria-label="Navegación móvil"]')!
    const mobileLogout = [...menu.querySelectorAll('button')].find((button) => button.textContent?.includes('Cerrar sesión'))
    expect([...menu.querySelectorAll('a')].find((link) => link.textContent === label)?.getAttribute('href')).toBe(destination)
    expect(container.querySelector('footer nav')).toBeNull()
    expect(container.querySelector('footer')?.textContent).toContain('107')
    expect(mobileLogout).toBeDefined()
    mobileLogout!.focus()
    await act(async () => mobileLogout!.click())
    expect(document.activeElement).toBe(toggle)
    expect(container.querySelector('footer')?.textContent).toContain('Acceso profesionales')
    expect(container.querySelector('a[href="/ingresar"]')).not.toBeNull()
    expect(container.querySelector('nav[aria-label="Navegación móvil"]')).toBeNull()
  })

  it('muestra Paciente como badge informativo sin enlace ni redirección en escritorio y móvil', async () => {
    sessionStorage.setItem('puntomed.identity.session', JSON.stringify({
      token: 'fictional.header.signature', expiresAt: Date.now() + 60000, role: 'Patient',
    }))
    fetchApi.mockImplementation(async (url: string) => {
      if (url.endsWith('/api/auth/me')) {
        return Response.json({ userId: 'user', role: 'Patient', patientId: 'patient' })
      }
      return Response.json([])
    })

    await act(async () => {
      root.render(<MemoryRouter initialEntries={['/mis-turnos']}><App /><LocationProbe /></MemoryRouter>)
    })

    expect(container.querySelector('output')?.textContent).toBe('/mis-turnos')
    expect(container.querySelector('main')?.className).toContain('flex-1')

    const desktopLinks = [...container.querySelectorAll('header a')]
    expect(desktopLinks.find((link) => link.textContent === 'Paciente')).toBeUndefined()

    const desktopBadge = [...container.querySelectorAll<HTMLSpanElement>('header span')].find((el) => el.textContent === 'Paciente')
    expect(desktopBadge).toBeDefined()
    expect(desktopBadge?.getAttribute('href')).toBeNull()

    await act(async () => { desktopBadge!.click() })
    expect(container.querySelector('output')?.textContent).toBe('/mis-turnos')

    const toggle = container.querySelector<HTMLButtonElement>('button[aria-label="Abrir menú"]')!
    await act(async () => toggle.click())
    const menu = container.querySelector('nav[aria-label="Navegación móvil"]')!
    expect([...menu.querySelectorAll('a')].find((link) => link.textContent === 'Paciente')).toBeUndefined()

    const mobileBadge = [...menu.querySelectorAll<HTMLSpanElement>('span')].find((el) => el.textContent === 'Paciente')
    expect(mobileBadge).toBeDefined()
    expect(mobileBadge?.getAttribute('href')).toBeNull()
    await act(async () => { mobileBadge!.click() })
    expect(container.querySelector('output')?.textContent).toBe('/mis-turnos')

    const mobileLogout = [...menu.querySelectorAll('button')].find((button) => button.textContent?.includes('Cerrar sesión'))
    expect(mobileLogout).toBeDefined()
    mobileLogout!.focus()
    await act(async () => mobileLogout!.click())
    expect(document.activeElement).toBe(toggle)
    expect(container.querySelector('a[href="/ingresar"]')).not.toBeNull()
  })

  it('redirecciona al returnTo interno tras ingresar como Paciente', async () => {
    const returnTo = '/reservar?professionalId=prof-1&startsAt=2026-12-08T12%3A00%3A00Z'
    const expiresAtUtc = new Date(Date.now() + 60000).toISOString()
    fetchApi
      .mockResolvedValueOnce(Response.json({ tokenType: 'Bearer', accessToken: 'tok', expiresAtUtc }))
      .mockResolvedValueOnce(Response.json({ userId: 'u1', role: 'Patient', patientId: 'p1' }))
      .mockImplementation(async (url: string) => Response.json(url.endsWith('/health') ? { status: 'ok' } : null, { status: url.endsWith('/health') ? 200 : 404 }))

    await render(`/ingresar?returnTo=${encodeURIComponent(returnTo)}`)
    input('email', 'paciente@example.test')
    input('password', 'contraseña')
    await submit()
    expect(container.textContent).toContain('Profesional no disponible')
  })


  it.each(['query', 'state', 'none', 'external'] as const)('handles the appointment context through header registration from %s', async (source) => {
    const returnTo = '/reservar?professionalId=prof-1&startsAt=2026-12-08T12%3A00%3A00Z&endsAt=2026-12-08T12%3A30%3A00Z'
    fetchApi
      .mockResolvedValueOnce(new Response(null, { status: 201 }))
      .mockResolvedValueOnce(Response.json({
        tokenType: 'Bearer', accessToken: 'fictional-token', expiresAtUtc: new Date(Date.now() + 60000).toISOString(),
      }))
      .mockResolvedValueOnce(Response.json({ userId: 'u1', role: 'Patient', patientId: 'p1' }))
      .mockImplementation(async (url: string) => url.endsWith('/health') ? Response.json({ status: 'ok' }) : new Response(null, { status: 404 }))

    await act(async () => {
      const entries = {
        query: `/ingresar?returnTo=${encodeURIComponent(returnTo)}`,
        state: { pathname: '/ingresar', state: { returnTo } },
        none: '/ingresar',
        external: '/ingresar?returnTo=https%3A%2F%2Fexample.test%2Freservar',
      }
      root.render(<MemoryRouter initialEntries={[entries[source]]}><App /><LocationProbe /></MemoryRouter>)
    })
    await act(async () => container.querySelector<HTMLAnchorElement>('header a[href="/registro"]')!.click())
    fillRegistration()
    await submit()
    input('email', 'ana@example.test')
    input('password', 'fictional password')
    await submit()

    expect(container.querySelector('output')?.textContent).toBe(source === 'query' || source === 'state' ? returnTo : '/centros')
  })

  it('ignora destinos returnTo externos inseguros tras ingresar como Paciente', async () => {
    const expiresAtUtc = new Date(Date.now() + 60000).toISOString()
    fetchApi
      .mockResolvedValueOnce(Response.json({ tokenType: 'Bearer', accessToken: 'tok', expiresAtUtc }))
      .mockResolvedValueOnce(Response.json({ userId: 'u1', role: 'Patient', patientId: 'p1' }))
      .mockImplementation(async (url: string) => Response.json(url.endsWith('/health') ? { status: 'ok' } : []))

    await act(async () => {
      root.render(<MemoryRouter initialEntries={['/ingresar?returnTo=//evil.example']}><App /><LocationProbe /></MemoryRouter>)
    })
    input('email', 'paciente@example.test')
    input('password', 'contraseña')
    await submit()
    expect(container.querySelector('output')?.textContent).toBe('/centros')
    const desktopLink = [...container.querySelectorAll('header a')].find((link) => link.textContent === 'Paciente')
    expect(desktopLink).toBeUndefined()
  })
})
