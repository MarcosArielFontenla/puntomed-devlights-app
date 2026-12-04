import { expect, it } from 'vitest'
import { filterCenters, normalizeText, specialtyIcon } from './presentation'
import type { Establishment } from './types'

const centers: Establishment[] = [
  {
    id: 1,
    name: 'Clínica Demo Santa Lucía',
    address: 'Av. Demo 1234',
    localityId: 1,
    localityName: 'Corrientes',
    province: 'Corrientes',
    phone: '+54 379 000-0001',
    email: null,
  },
  {
    id: 2,
    name: 'Sanatorio Demo del Litoral',
    address: 'Av. Ejemplo 789',
    localityId: 2,
    localityName: 'Goya',
    province: 'Corrientes',
    phone: '+54 3777 00-0003',
    email: 'turnos@litoral.puntomed.example',
  },
]

it('normalizeText ignora tildes y mayúsculas', () => {
  expect(normalizeText('  Cardiología ')).toBe('cardiologia')
})

it('sin filtros devuelve todos los centros', () => {
  expect(filterCenters(centers, '', '')).toHaveLength(2)
})

it('filtra por nombre sin importar tildes', () => {
  const result = filterCenters(centers, 'clinica', '')
  expect(result.map((c) => c.id)).toEqual([1])
})

it('filtra por localidad', () => {
  const result = filterCenters(centers, '', '2')
  expect(result.map((c) => c.id)).toEqual([2])
})

it('combina nombre y localidad', () => {
  expect(filterCenters(centers, 'litoral', '1')).toHaveLength(0)
})

it('usa un ícono genérico para una especialidad desconocida', () => {
  expect(specialtyIcon('Cardiología')).toBe('cardiology')
  expect(specialtyIcon('Algo inexistente')).toBe('medical_services')
})