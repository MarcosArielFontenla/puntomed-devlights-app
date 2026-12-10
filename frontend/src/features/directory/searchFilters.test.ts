import { expect, it } from 'vitest'
import { matchesName, readFilters, resolveSpecialty } from './searchFilters'

it('conserva los filtros de la URL y descarta una localidad mal formada', () => {
  const id = '7af043d5-8e8b-4b39-99de-68010c37c1d2'
  expect(readFilters(new URLSearchParams({ loc: id, q: 'Sofía', esp: 'Cardiología' })))
    .toEqual({ localityId: id, query: 'Sofía', specialtyName: 'Cardiología' })
  expect(readFilters(new URLSearchParams('loc=xyz')).localityId).toBe('')
})

it('distingue una especialidad desconocida del filtro vacío y compara sin tildes', () => {
  const items = [{ id: '1', name: 'Cardiología' }]
  expect(resolveSpecialty(items, '')).toEqual({ kind: 'none' })
  expect(resolveSpecialty(items, 'Neurología')).toEqual({ kind: 'unknown' })
  expect(resolveSpecialty(items, 'cardiologia')).toEqual({ kind: 'found', id: '1' })
  expect(matchesName('Dra. Sofía Demo', 'SOFIA')).toBe(true)
})
