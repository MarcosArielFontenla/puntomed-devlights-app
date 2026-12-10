import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter } from 'react-router'
import { expect, it } from 'vitest'
import { CenterCard } from './components/CenterCard'
import { EMERGENCY_DEMO_NOTICE, EmergencyNotice } from './components/EmergencyDeclaration'
import { SearchFiltersForm } from './components/SearchFiltersForm'
import type { SearchFilterValues } from './searchFilters'
import type { Establishment } from './types'

const center: Establishment = {
  id: 'a45c85b1-8dca-4d64-8174-afdd9388ab2d',
  name: 'Clínica Demo Santa Lucía',
  address: 'Av. Demo 1234',
  localityId: '143fe823-9832-42a2-9b25-6f10ee6449fa',
  localityName: 'Corrientes',
  province: 'Corrientes',
  phone: '+54 379 000-0001',
  email: null,
  hasEmergency24h: true,
}

const renderCard = (c: Establishment) =>
  renderToStaticMarkup(
    <MemoryRouter>
      <CenterCard center={c} />
    </MemoryRouter>,
  )

it('la tarjeta muestra el badge de guardia solo si el centro la declara y sin el texto secundario de demo', () => {
  const html = renderCard(center)
  expect(html).toContain('Guardia 24 hs')
  expect(html).not.toContain('declarada · dato de demo')

  expect(renderCard({ ...center, hasEmergency24h: false })).not.toContain('Guardia 24 hs')
})

it('el aviso identifica los datos de demo y aclara que la atención puede variar', () => {
  expect(EMERGENCY_DEMO_NOTICE).toContain('demostración')
  expect(EMERGENCY_DEMO_NOTICE).toContain('puede variar')
  expect(renderToStaticMarkup(<EmergencyNotice />)).toContain('puede variar')
})

const filters: SearchFilterValues = {
  query: '',
  localityId: '',
  specialtyName: '',
  coverageId: '',
  emergency24h: true,
}

const renderForm = (showEmergencyFilter?: boolean) =>
  renderToStaticMarkup(
    <SearchFiltersForm
      filters={filters}
      localities={[]}
      specialties={[]}
      nameLabel="Nombre"
      namePlaceholder="Ej."
      showEmergencyFilter={showEmergencyFilter}
      onChange={() => {}}
      onReset={() => {}}
    />,
  )

it('la casilla de guardia solo aparece en la búsqueda de centros y refleja el filtro', () => {
  const withFilter = renderForm(true)
  expect(withFilter).toContain('type="checkbox"')
  expect(withFilter).toContain('checked=""')
  expect(withFilter).toContain('Solo centros con guardia de 24 hs declarada')

  expect(renderForm()).not.toContain('type="checkbox"')
})