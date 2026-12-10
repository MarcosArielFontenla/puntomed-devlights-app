import { expect, it } from 'vitest'
import { buildSearchQuery, matchesName, readFilters, resolveSpecialty } from './searchFilters'

it('conserva los filtros de la URL y descarta localidad o cobertura mal formadas', () => {
  const id = '7af043d5-8e8b-4b39-99de-68010c37c1d2'
  const covId = '3fa85f64-5717-4562-b3fc-2c963f66afa6'
  expect(readFilters(new URLSearchParams({ loc: id, q: 'Sofía', esp: 'Cardiología', cob: covId })))
    .toEqual({ localityId: id, query: 'Sofía', specialtyName: 'Cardiología', coverageId: covId, emergency24h: false })
  expect(readFilters(new URLSearchParams('loc=xyz&cob=invalido')))
    .toMatchObject({ localityId: '', coverageId: '' })
})

it('arma el query string incluyendo coverageId solo cuando se informa', () => {
  expect(buildSearchQuery({ localityId: 'l-1', specialtyId: 's-1', coverageId: 'c-1' }))
    .toBe('?localityId=l-1&specialtyId=s-1&coverageId=c-1')
  expect(buildSearchQuery({ localityId: '', specialtyId: '', coverageId: '' })).toBe('')
})

it('distingue una especialidad desconocida del filtro vacío y compara sin tildes', () => {
  const items = [{ id: '1', name: 'Cardiología' }]
  expect(resolveSpecialty(items, '')).toEqual({ kind: 'none' })
  expect(resolveSpecialty(items, 'Neurología')).toEqual({ kind: 'unknown' })
  expect(resolveSpecialty(items, 'cardiologia')).toEqual({ kind: 'found', id: '1' })
  expect(matchesName('Dra. Sofía Demo', 'SOFIA')).toBe(true)
})

it('lee el filtro de guardia solo cuando vale 1', () => {
  expect(readFilters(new URLSearchParams('guardia=1')).emergency24h).toBe(true)
  expect(readFilters(new URLSearchParams('guardia=0')).emergency24h).toBe(false)
  expect(readFilters(new URLSearchParams('guardia=si')).emergency24h).toBe(false)
  expect(readFilters(new URLSearchParams()).emergency24h).toBe(false)
})

it('envía la guardia al backend solo cuando está activa y se combina con los otros filtros', () => {
  expect(buildSearchQuery({ emergency24h: false })).toBe('')
  expect(buildSearchQuery({ emergency24h: true })).toBe('?emergency24h=true')
  expect(buildSearchQuery({ localityId: 'l-1', specialtyId: 's-1', emergency24h: true })).toBe(
    '?localityId=l-1&specialtyId=s-1&emergency24h=true',
  )
})