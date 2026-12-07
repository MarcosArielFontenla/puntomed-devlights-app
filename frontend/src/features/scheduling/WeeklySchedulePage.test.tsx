// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { Link, MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi, type Mock } from 'vitest'
import { App } from '../../app/App'
import { scheduleZone, summarize, validate, type Interval } from './schedule'

const path = '/api/scheduling/me/weekly-schedule'
const morning = { dayOfWeek: 1, startTime: '07:00', endTime: '12:00' }
const afternoon = { dayOfWeek: 1, startTime: '16:00', endTime: '20:00' }
const week = (intervals: Interval[] = []) => Response.json({ timeZone: scheduleZone, intervals })
type Role = 'Patient' | 'Professional' | 'Admin'
let container: HTMLDivElement
let root: Root
let fetchApi: ReturnType<typeof vi.fn>
let scheduleFetch: Mock<(url: string, options?: RequestInit) => Promise<Response>>

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  vi.stubGlobal('scrollTo', vi.fn())
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
  scheduleFetch = vi.fn<(url: string, options?: RequestInit) => Promise<Response>>()
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.restoreAllMocks()
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

async function enter(role: Role = 'Professional', lifetime = 120000) {
  fetchApi = vi.fn(async (url: string, options?: RequestInit) => {
    if (url.endsWith('/api/auth/login')) return Response.json({
      accessToken: 'fictional-token', tokenType: 'Bearer', expiresAtUtc: new Date(Date.now() + lifetime).toISOString(),
    })
    if (url.endsWith('/api/auth/me')) return Response.json({ userId: 'fixture', role, patientId: null })
    if (url.endsWith(path)) return scheduleFetch(url, options)
    return Response.json(url.endsWith('/health') ? { status: 'ok' } : [])
  })
  vi.stubGlobal('fetch', fetchApi)
  await act(async () => {
    root.render(<MemoryRouter initialEntries={['/profesional/horarios', '/ingresar']} initialIndex={1}><App /><Link id="test-schedule-route" to="/profesional/horarios">Open protected route</Link></MemoryRouter>)
  })
  container.querySelector<HTMLInputElement>('input[name=email]')!.value = 'example@example.test'
  container.querySelector<HTMLInputElement>('input[name=password]')!.value = 'fictional-password'
  await submit()
}

const submit = () => act(async () => {
  container.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
})
const click = (element: HTMLElement) => act(async () => element.click())
const byLabel = <T extends HTMLElement>(label: string) => container.querySelector<T>(`[aria-label="${label}"]`)!
const save = () => container.querySelector<HTMLButtonElement>('button[type=submit]')!
const button = (label: string) => [...container.querySelectorAll('button')].find((b) => b.textContent === label)!
const scheduleLink = () => container.querySelector<HTMLAnchorElement>('header a[href="/profesional/horarios"]')
const open = () => click(scheduleLink()!)

async function change(label: string, value: string) {
  const element = byLabel<HTMLInputElement>(label)
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(element, value)
    element.dispatchEvent(new Event('input', { bubbles: true }))
    element.dispatchEvent(new Event('change', { bubbles: true }))
  })
}

describe('Weekly schedule', () => {
  it('calculates the 48-hour, 96-slot week and does not combine partial intervals', () => {
    const fixture = Array.from({ length: 5 }, (_, i) =>
      [morning, afternoon].map((interval) => ({ ...interval, dayOfWeek: i + 1 }))).flat()
    fixture.push({ dayOfWeek: 6, startTime: '09:00', endTime: '12:00' })
    expect(summarize(fixture)).toEqual({ minutes: 2880, slots: 96 })
    expect(summarize([{ ...morning, endTime: '07:20' }, { ...afternoon, endTime: '16:20' }]).slots).toBe(0)
    expect(validate([morning, { ...afternoon, startTime: '12:00' }])).toEqual({})
    expect(Object.keys(validate([morning, { ...afternoon, startTime: '11:59' }]))).toEqual(['0', '1'])
  })

  it('uses 24-hour text controls and defers partial time errors until blur', async () => {
    scheduleFetch.mockResolvedValueOnce(week([morning, afternoon]))
    await enter()
    await open()

    const opening = byLabel<HTMLInputElement>('Lunes, franja 1, desde')
    const closing = byLabel<HTMLInputElement>('Lunes, franja 1, hasta')
    expect(opening.type).toBe('text')
    expect(opening.inputMode).toBe('numeric')
    expect(opening.tabIndex).toBe(0)
    expect([opening.value, closing.value]).toEqual(['07:00', '12:00'])
    expect(byLabel<HTMLInputElement>('Lunes, franja 2, desde').value).toBe('16:00')
    expect(byLabel<HTMLInputElement>('Lunes, franja 2, hasta').value).toBe('20:00')

    await act(async () => opening.focus())
    expect(document.activeElement).toBe(opening)
    await change('Lunes, franja 1, desde', '00')
    expect(opening.value).toBe('00')
    expect(opening.getAttribute('aria-invalid')).toBe('false')
    expect(save().disabled).toBe(true)
    await act(async () => closing.focus())
    expect(opening.getAttribute('aria-invalid')).toBe('true')
    expect(document.getElementById(opening.getAttribute('aria-describedby')!)?.textContent).toContain('HH:mm')

    await act(async () => opening.focus())
    for (const invalid of ['2400', '0760', '07:00 AM']) {
      await change('Lunes, franja 1, desde', invalid)
      await act(async () => closing.focus())
      expect(opening.getAttribute('aria-invalid')).toBe('true')
      expect(save().disabled).toBe(true)
      await act(async () => opening.focus())
    }
    await change('Lunes, franja 1, desde', '0000')
    expect(opening.value).toBe('00:00')
    await change('Lunes, franja 1, hasta', '1201')
    expect(closing.value).toBe('12:01')
    expect(save().disabled).toBe(false)
  })

  it('sends canonical HH:mm and reloads the 49-hour and 98-slot scenario', async () => {
    const reference = Array.from({ length: 5 }, (_, index) =>
      [morning, afternoon].map((row) => ({ ...row, dayOfWeek: index + 1 }))).flat()
    reference.push({ dayOfWeek: 6, startTime: '09:00', endTime: '12:00' })
    const replacement = reference.map((row) => row.dayOfWeek === 6 ? { ...row, startTime: '08:00' } : row)
    scheduleFetch.mockResolvedValueOnce(week(reference)).mockResolvedValueOnce(week(replacement))
      .mockResolvedValueOnce(week(replacement))
    await enter()
    await open()
    expect(container.textContent).toContain('48 h 0 min')
    expect(container.textContent).toContain('96 turnos de 30 min')
    await change('Sábado, franja 1, desde', '0800')
    expect(container.textContent).toContain('49 h 0 min')
    expect(container.textContent).toContain('98 turnos de 30 min')
    await submit()
    expect(JSON.parse(String(scheduleFetch.mock.calls[1][1]?.body))).toEqual({ intervals: replacement })
    expect(container.textContent).toContain('Horario guardado.')
    await click(container.querySelector('nav a[href="/"]')!)
    await open()
    expect(byLabel<HTMLInputElement>('Sábado, franja 1, desde').value).toBe('08:00')
    expect(container.textContent).toContain('98 turnos de 30 min')
  })

  it.each(['Patient', 'Admin'] as const)('hides the nav and blocks direct route for %s', async (role) => {
    await enter(role)
    expect(scheduleLink()).toBeNull()
    await click(container.querySelector<HTMLElement>('#test-schedule-route')!)
    expect(container.querySelector('[role=alert]')?.textContent).toContain('No ten')
    expect(scheduleFetch).not.toHaveBeenCalled()
  })

  it('loads saved split days, sends the token, and supports returning to reload', async () => {
    let resolve!: (response: Response) => void
    scheduleFetch.mockImplementationOnce(() => new Promise<Response>((done) => { resolve = done }))
      .mockResolvedValueOnce(week([morning]))
    await enter()
    await open()
    expect(container.textContent).toContain('Cargando el horario')
    await act(async () => resolve(week([morning, afternoon])))
    expect(byLabel<HTMLInputElement>('Lunes, franja 2, desde').value).toBe('16:00')
    expect(new Headers(scheduleFetch.mock.calls[0][1]?.headers).get('Authorization')).toBe('Bearer fictional-token')
    await click(container.querySelector('nav a[href="/"]')!)
    await open()
    expect(byLabel<HTMLInputElement>('Lunes, franja 1, desde').value).toBe('07:00')
    expect(byLabel('Lunes, franja 2, desde')).toBeNull()
  })

  it('edits, validates overlaps, discards changes and accepts the canonical save response', async () => {
    scheduleFetch.mockResolvedValueOnce(week([morning])).mockResolvedValueOnce(week([morning, afternoon]))
    await enter()
    await open()
    await click(byLabel('Agregar franja a Lunes'))
    expect(save().disabled).toBe(true)
    await change('Lunes, franja 2, desde', '11:00')
    await change('Lunes, franja 2, hasta', '13:00')
    expect(container.textContent).toContain('no pueden superponerse')
    await change('Lunes, franja 2, desde', '14:00')
    expect(save().disabled).toBe(true)
    await change('Lunes, franja 2, hasta', '16:00')
    expect(save().disabled).toBe(false)
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    await click(button('Descartar cambios'))
    expect(byLabel<HTMLInputElement>('Lunes, franja 2, desde').value).toBe('14:00')
    confirm.mockReturnValue(true)
    await click(button('Descartar cambios'))
    expect(byLabel('Lunes, franja 2, desde')).toBeNull()
    await click(byLabel('Agregar franja a Lunes'))
    await change('Lunes, franja 2, desde', '12:00')
    await change('Lunes, franja 2, hasta', '16:00')
    await submit()
    const request = JSON.parse(String(scheduleFetch.mock.calls[1][1]?.body))
    expect(request).toEqual({ intervals: [morning, { dayOfWeek: 1, startTime: '12:00', endTime: '16:00' }] })
    expect(byLabel<HTMLInputElement>('Lunes, franja 2, desde').value).toBe('16:00')
    expect(container.textContent).toContain('Horario guardado.')
  })

  it('keeps input on failed save and prevents duplicate requests', async () => {
    let resolve!: (response: Response) => void
    scheduleFetch.mockResolvedValueOnce(week()).mockImplementationOnce(() => new Promise<Response>((done) => { resolve = done }))
    await enter()
    await open()
    expect(container.textContent).toContain('No hay franjas')
    await click(byLabel('Habilitar Lunes'))
    await change('Lunes, franja 1, desde', '07:00')
    await change('Lunes, franja 1, hasta', '12:00')
    await submit()
    await submit()
    expect(scheduleFetch).toHaveBeenCalledTimes(2)
    expect(save().disabled).toBe(true)
    await act(async () => resolve(new Response(null, { status: 403 })))
    expect(container.querySelector('[role=alert]')?.textContent).toContain('No tenés permiso')
    expect(byLabel<HTMLInputElement>('Lunes, franja 1, desde').value).toBe('07:00')
    expect(scheduleLink()).not.toBeNull()
  })

  it('removes intervals, confirms clearing, and saves an explicitly empty collection', async () => {
    scheduleFetch.mockResolvedValueOnce(week([morning, afternoon])).mockResolvedValueOnce(week())
    await enter()
    await open()
    await click(byLabel('Quitar franja 2 de Lunes'))
    expect(byLabel('Lunes, franja 2, desde')).toBeNull()
    await click(byLabel('Habilitar Lunes'))
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
    await submit()
    expect(scheduleFetch).toHaveBeenCalledTimes(1)
    confirm.mockReturnValue(true)
    await submit()
    expect(JSON.parse(String(scheduleFetch.mock.calls[1][1]?.body))).toEqual({ intervals: [] })
    expect(container.textContent).toContain('Horario guardado.')
  })

  it.each([401, 403, 200])('handles load status %s without inventing an empty schedule', async (status) => {
    scheduleFetch.mockResolvedValueOnce(Response.json({ intervals: null }, { status }))
    await enter()
    await open()
    if (status === 401) {
      expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
      expect(scheduleLink()).toBeNull()
    } else {
      expect(container.querySelector('[role=alert]')).not.toBeNull()
      expect(container.textContent).not.toContain('No hay franjas')
      expect(scheduleLink()).not.toBeNull()
    }
  })

  it('returns to login when the session expires', async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] })
    scheduleFetch.mockResolvedValueOnce(week([morning]))
    await enter('Professional', 1000)
    await open()
    await act(async () => vi.advanceTimersByTime(1000))
    expect(container.querySelector('h1')?.textContent).toBe('Ingresar')
    expect(scheduleLink()).toBeNull()
  })
})
