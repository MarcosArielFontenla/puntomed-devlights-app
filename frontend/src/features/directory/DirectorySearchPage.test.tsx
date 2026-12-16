// @vitest-environment jsdom
import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { Link, MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { CenterDetailPage } from './pages/CenterDetailPage'
import { DirectorySearchPage } from './pages/DirectorySearchPage'
import type { Establishment } from './types'

const localityId = '11111111-1111-1111-1111-111111111111'
const specialtyId = '22222222-2222-2222-2222-222222222222'
const osdeId = '33333333-3333-3333-3333-333333333333'
const pamiId = '44444444-4444-4444-4444-444444444444'
const galenoId = '55555555-5555-5555-5555-555555555555'

const sofia = {
  id: 'aaaa1111-1111-1111-1111-111111111111',
  name: 'Dra. Sofía Demo',
  acceptsPrivateCare: true,
  specialty: { id: specialtyId, name: 'Cardiología' },
  establishment: {
    id: 'e-1',
    name: 'Clínica Demo Santa Lucía',
    address: 'Av. Demo 1234',
    contact: '+54 379 000-0001',
    location: { id: localityId, name: 'Corrientes' },
    province: 'Corrientes',
  },
  coverages: [{ id: osdeId, name: 'OSDE' }],
}

const martin = {
  id: 'bbbb2222-2222-2222-2222-222222222222',
  name: 'Dr. Martín Ejemplo',
  acceptsPrivateCare: true,
  specialty: { id: specialtyId, name: 'Cardiología' },
  establishment: {
    id: 'e-2',
    name: 'Centro Médico Demo Costanera',
    address: 'Calle Ficticia 456',
    contact: '+54 379 000-0002',
    location: { id: localityId, name: 'Corrientes' },
    province: 'Corrientes',
  },
  coverages: [{ id: pamiId, name: 'PAMI' }],
}

const santaLucia: Establishment = {
  id: 'e-1',
  name: 'Clínica Demo Santa Lucía',
  address: 'Av. Demo 1234',
  localityId,
  localityName: 'Corrientes',
  province: 'Corrientes',
  phone: '+54 379 000-0001',
  email: null,
  hasEmergency24h: true,
}

let root: Root
let container: HTMLDivElement

beforeEach(() => {
  vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true)
  container = document.createElement('div')
  document.body.append(container)
  root = createRoot(container)
})

afterEach(async () => {
  await act(async () => root.unmount())
  container.remove()
  vi.unstubAllGlobals()
})

function stubDirectoryFetch(centers: Establishment[] = []) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL) => {
    const url = String(input)
    if (url.endsWith('/api/directory/localities')) {
      return Response.json([{ id: localityId, name: 'Corrientes', province: 'Corrientes' }])
    }
    if (url.endsWith('/api/directory/specialties')) {
      return Response.json([{ id: specialtyId, name: 'Cardiología' }])
    }
    if (url.endsWith('/api/directory/coverages')) {
      return Response.json([
        { id: osdeId, name: 'OSDE' },
        { id: pamiId, name: 'PAMI' },
        { id: galenoId, name: 'Galeno' },
      ])
    }
    if (url.includes('/api/directory/establishments/search')) {
      const emergency = new URL(url, 'http://localhost').searchParams.get('emergency24h') === 'true'
      return Response.json(emergency ? centers.filter((center) => center.hasEmergency24h) : centers)
    }
    if (url.includes('/api/professionals/next-availability')) {
      return Response.json({ [sofia.id]: '2026-12-18T02:30:00Z', [martin.id]: null })
    }
    if (url.includes('/api/professionals/search')) {
      const parsed = new URL(url, 'http://localhost')
      const coverage = parsed.searchParams.get('coverageId')
      if (coverage === osdeId) return Response.json([sofia])
      if (coverage === pamiId) return Response.json([martin])
      if (coverage === galenoId) return Response.json([])
      return Response.json([sofia, martin])
    }
    return new Response(null, { status: 404 })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

async function renderPage(initialEntry: string, kind: 'professionals' | 'centers') {
  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={[initialEntry]}>
        <Routes>
          <Route path="/profesionales" element={<DirectorySearchPage kind={kind} />} />
          <Route path="/centros" element={<DirectorySearchPage kind={kind} />} />
        </Routes>
      </MemoryRouter>,
    )
  })
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
}

async function selectValue(labelId: string, value: string) {
  const select = container.querySelector(`select[aria-labelledby="${labelId}"]`) as HTMLSelectElement | null
  expect(select).not.toBeNull()
  await act(async () => {
    select!.value = value
    select!.dispatchEvent(new Event('change', { bubbles: true }))
  })
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
}

describe('DirectorySearchPage — guardia declarada', () => {
  it.each(['/centros', '/centros?guardia=1'])('muestra el aviso cuando hay centros con guardia en %s', async (url) => {
    stubDirectoryFetch([santaLucia])
    await renderPage(url, 'centers')

    const notice = container.querySelector('[role="note"]')
    expect(notice).not.toBeNull()
    expect(notice?.textContent).toContain('la declara cada establecimiento y es ficticia')
    expect(notice?.textContent).toContain('La disponibilidad de atención puede variar.')
    expect(container.querySelector('article footer')?.textContent).toContain('declarada · dato de demo')
  })

  it('omite el aviso cuando la búsqueda oculta todos los centros con guardia', async () => {
    const costanera = { ...santaLucia, id: 'e-2', name: 'Centro Médico Demo Costanera', hasEmergency24h: false }
    stubDirectoryFetch([santaLucia, costanera])
    await renderPage('/centros?q=Costanera', 'centers')

    expect(container.querySelector('article')?.textContent).toContain(costanera.name)
    expect(container.querySelector('[role="note"]')).toBeNull()
  })
})

it('mantiene las fichas accesibles cuando la búsqueda solo devuelve centros sin coordenadas', async () => {
  const santaLuciaOnMap = { ...santaLucia, latitude: -27.4708, longitude: -58.8335 }
  const plaza = { ...santaLucia, id: 'e-2', name: 'Consultorios Demo Plaza', hasEmergency24h: false }
  stubDirectoryFetch([santaLuciaOnMap, plaza])
  await renderPage('/centros?q=Plaza', 'centers')

  expect(container.querySelector('[aria-label="Mapa de establecimientos"]')).toBeNull()
  expect(container.querySelector('article a')?.getAttribute('href')).toBe('/centros/e-2')
})

describe('DirectorySearchPage — filtro por cobertura', () => {
  it('distingue profesionales al filtrar por cobertura, combina filtros, muestra estado vacío y recupera resultados al limpiar', async () => {
    const fetchMock = stubDirectoryFetch()
    await renderPage('/profesionales', 'professionals')
    expect(container.textContent).toContain('23:30')
    expect(container.textContent).toContain('Sin turnos en los próximos 14 días')
    expect(vi.mocked(fetch).mock.calls.filter(([url]) => String(url).includes('/next-availability'))).toHaveLength(1)

    expect(container.textContent).toContain('Mostrando 2 profesionales publicados.')
    expect(container.textContent).toContain('Dra. Sofía Demo')
    expect(container.textContent).toContain('Dr. Martín Ejemplo')

    await selectValue('search-coverage', osdeId)
    expect(container.textContent).toContain('Mostrando 1 profesional publicado.')
    expect(container.textContent).toContain('Dra. Sofía Demo')
    expect(container.textContent).toContain('Coberturas:')
    expect(container.textContent).toContain('OSDE')
    expect(container.textContent).toContain('Particular')
    expect(container.textContent).not.toContain('Dr. Martín Ejemplo')

    await selectValue('search-locality', localityId)
    await selectValue('search-specialty', 'Cardiología')
    expect(fetchMock).toHaveBeenCalledWith(
      expect.stringMatching(
        new RegExp(`/api/professionals/search\\?localityId=${localityId}&specialtyId=${specialtyId}&coverageId=${osdeId}$`),
      ),
      expect.any(Object),
    )

    await selectValue('search-coverage', galenoId)
    expect(container.textContent).toContain('No encontramos profesionales con esos filtros')

    const clearEmptyButton = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Limpiar filtros'),
    )
    expect(clearEmptyButton).toBeDefined()
    await act(async () => {
      clearEmptyButton!.click()
    })
    await act(async () => {
      await new Promise((resolve) => setTimeout(resolve, 0))
    })

    expect(container.textContent).toContain('Dra. Sofía Demo')
    expect(container.textContent).toContain('Dr. Martín Ejemplo')
  })

  it('no muestra el selector de cobertura ni consulta /api/directory/coverages en centros', async () => {
    const fetchMock = stubDirectoryFetch()
    await renderPage('/centros', 'centers')

    expect(container.querySelector('select[aria-labelledby="search-coverage"]')).toBeNull()
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes('/api/directory/coverages'))).toBe(false)
  })

  it('renderiza sin errores todas las combinaciones de coberturas y atención particular', async () => {
    const baseProfile = {
      specialty: { id: specialtyId, name: 'Cardiología' },
      establishment: sofia.establishment,
    }
    const onlyCoverages = { ...baseProfile, id: 'p-1', name: 'Dr. Solo Coberturas', acceptsPrivateCare: false, coverages: [{ id: osdeId, name: 'OSDE' }] }
    const onlyPrivateUndefined = { ...baseProfile, id: 'p-2', name: 'Dra. Solo Particular', acceptsPrivateCare: true }
    const both = { ...baseProfile, id: 'p-3', name: 'Dra. Ambas', acceptsPrivateCare: true, coverages: [{ id: pamiId, name: 'PAMI' }] }
    const none = { ...baseProfile, id: 'p-4', name: 'Dr. Ninguna', acceptsPrivateCare: false, coverages: [] }

    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => {
        const url = String(input)
        if (url.endsWith('/api/directory/localities')) return Response.json([])
        if (url.endsWith('/api/directory/specialties')) return Response.json([])
        if (url.endsWith('/api/directory/coverages')) return Response.json([])
        if (url.includes('/api/professionals/search')) {
          return Response.json([onlyCoverages, onlyPrivateUndefined, both, none])
        }
        return new Response(null, { status: 404 })
      }),
    )

    await renderPage('/profesionales', 'professionals')

    const cards = Array.from(container.querySelectorAll('article'))
    expect(cards).toHaveLength(4)
    expect(cards[0].textContent).toContain('No se pudo consultar la disponibilidad.')

    expect(cards[0].textContent).toContain('Coberturas:')
    expect(cards[0].textContent).toContain('OSDE')
    expect(cards[0].textContent).not.toContain('Particular')

    expect(cards[1].textContent).toContain('Coberturas:')
    expect(cards[1].textContent).toContain('Particular')

    expect(cards[2].textContent).toContain('Coberturas:')
    expect(cards[2].textContent).toContain('PAMI')
    expect(cards[2].textContent).toContain('Particular')

    expect(cards[3].textContent).toContain('Dr. Ninguna')
    expect(cards[3].textContent).not.toContain('Coberturas:')
    expect(cards[3].textContent).not.toContain('Particular')
  })
})

it('abre el perfil del centro y descarta resultados al navegar a otro centro', async () => {
  const centerA = localityId
  const centerB = specialtyId
  let finish!: (response: Response) => void
  vi.stubGlobal('fetch', vi.fn(async (input: RequestInfo | URL) => {
    const url = new URL(String(input), 'http://localhost')
    if (url.pathname.endsWith('/next-availability')) return Response.json({})
    if (url.pathname.includes('/directory/')) return Response.json(santaLucia)
    if (url.searchParams.get('establishmentId') === centerA) return Response.json([sofia])
    if (url.searchParams.get('establishmentId') === centerB) return new Promise<Response>(resolve => { finish = resolve })
    throw new Error('Consulta sin centro')
  }))
  await act(async () => root.render(<MemoryRouter initialEntries={['/centros/' + centerA]}>
    <Link to={'/centros/' + centerB}>Otro centro</Link>
    <Routes><Route path="/centros/:id" element={<CenterDetailPage />} /></Routes>
  </MemoryRouter>))
  expect(container.querySelector(`a[href="/profesionales/${sofia.id}"]`)?.textContent).toBe('Ver perfil')
  await act(async () => container.querySelector('a')!.click())
  expect(container.textContent).not.toContain(sofia.name)
  await act(async () => finish(Response.json([])))
  expect(container.textContent).toContain('Este centro todavía no tiene profesionales publicados')
})
