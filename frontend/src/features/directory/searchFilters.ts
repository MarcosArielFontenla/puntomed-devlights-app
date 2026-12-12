import { normalizeText } from './presentation'
import type { CatalogItem } from './types'

/**
 * Filtros de búsqueda tal como viajan en la URL. Son los mismos parámetros que ya usan
 * el inicio (Home) y la ficha del profesional:
 *   ?q=<texto>&loc=<id de localidad>&esp=<nombre de la especialidad>&cob=<id de cobertura>&guardia=1
 * `cob` solo aplica a la búsqueda de profesionales; `guardia=1` solo aplica a la búsqueda de centros.
 * Por eso la especialidad se guarda por NOMBRE en la URL (/profesionales?esp=Cardiología)
 * y se traduce a id recién al consultar la API.
 */
export interface SearchFilterValues {
  /** Texto libre: filtra por nombre en el navegador (no dispara una consulta nueva). */
  query: string
  localityId: string
  specialtyName: string
  coverageId: string
  /** Solo centros que declaran guardia de 24 hs. */
  emergency24h: boolean
}

/** Filtros que sí viajan al backend. Vacío o ausente = sin filtro. */
export interface ServerFilters {
  establishmentId?: string
  localityId?: string
  specialtyId?: string
  coverageId?: string
  emergency24h?: boolean
}

const guidPattern = /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i

/** Lee los filtros de la URL. Localidad o cobertura con formato inválido se ignoran (evita un 400). */
export function readFilters(params: URLSearchParams): SearchFilterValues {
  const loc = params.get('loc') ?? ''
  const cob = params.get('cob') ?? ''
  return {
    query: params.get('q') ?? '',
    localityId: guidPattern.test(loc) ? loc : '',
    specialtyName: params.get('esp') ?? '',
    coverageId: guidPattern.test(cob) ? cob : '',
    emergency24h: params.get('guardia') === '1',
  }
}

/** Resultado de traducir el nombre de la URL al catálogo real de especialidades. */
export type SpecialtySelection =
  | { kind: 'none' } // no se filtró por especialidad
  | { kind: 'found'; id: string }
  | { kind: 'unknown' } // la URL pide una especialidad que no existe o está inactiva

/** Busca la especialidad por nombre sin importar mayúsculas ni tildes ("cardiologia" == "Cardiología"). */
export function resolveSpecialty(specialties: CatalogItem[], name: string): SpecialtySelection {
  const wanted = normalizeText(name)
  if (!wanted) return { kind: 'none' }

  const match = specialties.find((s) => normalizeText(s.name) === wanted)
  return match ? { kind: 'found', id: match.id } : { kind: 'unknown' }
}

/** Arma el query string solo con los filtros informados: "" o "?localityId=...&specialtyId=...&coverageId=...&emergency24h=true". */
export function buildSearchQuery(filters: ServerFilters): string {
  const params = new URLSearchParams()
  if (filters.establishmentId) params.set('establishmentId', filters.establishmentId)
  if (filters.localityId) params.set('localityId', filters.localityId)
  if (filters.specialtyId) params.set('specialtyId', filters.specialtyId)
  if (filters.coverageId) params.set('coverageId', filters.coverageId)
  if (filters.emergency24h) params.set('emergency24h', 'true')
  const query = params.toString()
  return query ? `?${query}` : ''
}

/** Filtro de texto por nombre, sin tildes ni mayúsculas. Texto vacío = todo coincide. */
export function matchesName(name: string, query: string): boolean {
  const q = normalizeText(query)
  return !q || normalizeText(name).includes(q)
}