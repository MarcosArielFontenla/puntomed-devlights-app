import { expect, it } from 'vitest'
import { filterCenters, getCenterMarkers, normalizeText, specialtyIcon } from './presentation'
import type { Establishment } from './types'

const corrientesId = '143fe823-9832-42a2-9b25-6f10ee6449fa'
const goyaId = 'fa50eb13-74b4-48c0-8616-6f19ad60a1c5'

const centers: Establishment[] = [
  {
    id: 'a45c85b1-8dca-4d64-8174-afdd9388ab2d',
    name: 'Clínica Demo Santa Lucía',
    address: 'Av. Demo 1234',
    localityId: corrientesId,
    localityName: 'Corrientes',
    province: 'Corrientes',
    phone: '+54 379 000-0001',
    email: null,
    hasEmergency24h: true,
  },
  {
    id: '01e2b62e-da22-4e99-b995-dec5a423f282',
    name: 'Sanatorio Demo del Litoral',
    address: 'Av. Ejemplo 789',
    localityId: goyaId,
    localityName: 'Goya',
    province: 'Corrientes',
    phone: '+54 3777 00-0003',
    email: 'turnos@litoral.puntomed.example',
    hasEmergency24h: false,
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
  expect(result).toEqual([centers[0]])
})

it('filtra por localidad', () => {
  const result = filterCenters(centers, '', goyaId)
  expect(result).toEqual([centers[1]])
})

it('combina nombre y localidad', () => {
  expect(filterCenters(centers, 'litoral', corrientesId)).toHaveLength(0)
})

it('cada marcador conserva su centro y descarta coordenadas incompletas o inválidas', () => {
  const mapped = { ...centers[0], latitude: -27.4708, longitude: -58.8335 }
  expect(getCenterMarkers([
    mapped,
    centers[1],
    { ...centers[1], latitude: -29.14, longitude: null },
    { ...centers[1], latitude: 91, longitude: -59.26 },
    { ...centers[1], latitude: -29.14, longitude: Number.NaN },
  ])).toEqual([{ center: mapped, position: [-27.4708, -58.8335] }])
})

it('usa un ícono genérico para una especialidad desconocida', () => {
  expect(specialtyIcon('Cardiología')).toBe('cardiology')
  expect(specialtyIcon('Algo inexistente')).toBe('medical_services')
})
