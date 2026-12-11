import type { Establishment } from './types'

/** Minúsculas y sin tildes, para comparar textos ("Cardiología" == "cardiologia"). */
export function normalizeText(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()
}

// Íconos de Material Symbols por especialidad (claves normalizadas)
const SPECIALTY_ICONS: Record<string, string> = {
  cardiologia: 'cardiology',
  pediatria: 'child_care',
  dermatologia: 'dermatology',
  traumatologia: 'orthopedics',
  oftalmologia: 'ophthalmology',
  odontologia: 'dentistry',
  ginecologia: 'pregnant_woman',
  'clinica medica': 'stethoscope',
}

/** Ícono para una especialidad; si no hay uno específico, uno genérico. */
export function specialtyIcon(name: string): string {
  return SPECIALTY_ICONS[normalizeText(name)] ?? 'medical_services'
}

/** "Goya, Corrientes" */
export function formatLocation(center: Pick<Establishment, 'localityName' | 'province'>): string {
  return `${center.localityName}, ${center.province}`
}

export type CenterMarker = {
  center: Establishment
  position: [number, number]
}

export function getCenterMarkers(centers: Establishment[]): CenterMarker[] {
  return centers.flatMap((center) => {
    const { latitude, longitude } = center
    if (typeof latitude !== 'number' || typeof longitude !== 'number' ||
        !(Math.abs(latitude) <= 90 && Math.abs(longitude) <= 180)) return []

    return [{ center, position: [latitude, longitude] }]
  })
}

/** Filtra por nombre y por id de localidad */
export function filterCenters(
  centers: Establishment[],
  query: string,
  localityId: string,
): Establishment[] {
  const q = normalizeText(query)

  return centers.filter((center) => {
    const matchesQuery = !q || normalizeText(center.name).includes(q)
    const matchesLocality = !localityId || center.localityId === localityId
    return matchesQuery && matchesLocality
  })
}
