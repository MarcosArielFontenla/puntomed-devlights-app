// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { Home } from './Home'

const localityId = '11111111-1111-1111-1111-111111111111'
const specialtyId = '22222222-2222-2222-2222-222222222222'

let root: Root
let container: HTMLDivElement

function LocationProbe() {
  const { pathname, search } = useLocation()
  return <output data-testid="location">{`${pathname}${search}`}</output>
}

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL) => {
      const url = String(input)
      if (url.endsWith('/api/directory/localities')) {
        return Response.json([{ id: localityId, name: 'Corrientes', province: 'Corrientes' }])
      }
      if (url.endsWith('/api/directory/specialties')) {
        return Response.json([{ id: specialtyId, name: 'Cardiología' }])
      }
      if (url.endsWith('/api/directory/establishments')) {
        return Response.json([])
      }
      return new Response(null, { status: 404 })
    }),
  )
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.unstubAllGlobals()
})

async function renderHome() {
  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={['/']}>
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/profesionales" element={<LocationProbe />} />
          <Route path="/centros" element={<LocationProbe />} />
        </Routes>
      </MemoryRouter>,
    )
  })
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
}

async function setInputValue(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set
  await act(async () => {
    setter?.call(input, value)
    input.dispatchEvent(new Event('input', { bubbles: true }))
    input.dispatchEvent(new Event('change', { bubbles: true }))
  })
}

async function selectValue(labelId: string, value: string) {
  const select = container.querySelector(`select[aria-labelledby="${labelId}"]`) as HTMLSelectElement | null
  expect(select).not.toBeNull()
  await act(async () => {
    select!.value = value
    select!.dispatchEvent(new Event('change', { bubbles: true }))
  })
}

describe('Home — buscador inicial', () => {
  it('en modo Profesionales muestra Nombre, Localidad y Especialidad y navega con los 3 filtros', async () => {
    await renderHome()

    expect(container.textContent).toContain('Nombre del profesional')
    const input = container.querySelector('input[type="text"]') as HTMLInputElement | null
    expect(input).not.toBeNull()

    await setInputValue(input!, 'Sofía')
    await selectValue('home-locality', localityId)
    await selectValue('home-specialty', 'Cardiología')

    expect(container.querySelector('button[type="submit"]')?.textContent).toContain('Buscar profesionales')
    const form = container.querySelector('form')!
    await act(async () => {
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    const navigated = container.querySelector('[data-testid="location"]')?.textContent
    expect(navigated).toBe(`/profesionales?q=Sof%C3%ADa&loc=${localityId}&esp=Cardiolog%C3%ADa`)
  })

  it('al cambiar a Centros médicos actualiza el label a Nombre del centro y navega con los 3 filtros', async () => {
    await renderHome()

    const centersTab = Array.from(container.querySelectorAll('button[role="tab"]')).find((b) =>
      b.textContent?.includes('Centros médicos'),
    )
    expect(centersTab).toBeDefined()
    await act(async () => {
      centersTab!.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(container.textContent).toContain('Nombre del centro')
    const input = container.querySelector('input[type="text"]') as HTMLInputElement | null
    await setInputValue(input!, 'Santa Lucía')
    await selectValue('home-locality', localityId)
    await selectValue('home-specialty', 'Cardiología')

    expect(container.querySelector('button[type="submit"]')?.textContent).toContain('Buscar centros médicos')
    const form = container.querySelector('form')!
    await act(async () => {
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    const navigated = container.querySelector('[data-testid="location"]')?.textContent
    expect(navigated).toBe(`/centros?q=Santa+Luc%C3%ADa&loc=${localityId}&esp=Cardiolog%C3%ADa`)
  })

  it('navega sin query string cuando se envía el formulario vacío', async () => {
    await renderHome()

    const form = container.querySelector('form')!
    await act(async () => {
      form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }))
    })

    expect(container.querySelector('[data-testid="location"]')?.textContent).toBe('/profesionales')
  })
})
