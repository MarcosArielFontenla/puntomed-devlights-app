import { getJson } from '../../lib/api'
import { buildSearchQuery, type ServerFilters } from './searchFilters'
import type { CatalogItem, Establishment, Locality } from './types'

// Las listas nunca deberían dar 404; si pasara, se tratan como lista vacía.
export async function getLocalities(signal?: AbortSignal): Promise<Locality[]> {
  return (await getJson<Locality[]>('/api/directory/localities', signal)) ?? []
}

export async function getSpecialties(signal?: AbortSignal): Promise<CatalogItem[]> {
  return (await getJson<CatalogItem[]>('/api/directory/specialties', signal)) ?? []
}

export async function getCoverages(signal?: AbortSignal): Promise<CatalogItem[]> {
  return (await getJson<CatalogItem[]>('/api/directory/coverages', signal)) ?? []
}

export async function getEstablishments(signal?: AbortSignal): Promise<Establishment[]> {
  return (await getJson<Establishment[]>('/api/directory/establishments', signal)) ?? []
}

/**
 * Búsqueda combinada: localidad y/o especialidad (la especialidad se deriva de los profesionales
 * publicados y activos del centro). Sin filtros devuelve todos los centros activos.
 */
export async function searchEstablishments(
  filters: ServerFilters,
  signal?: AbortSignal,
): Promise<Establishment[]> {
  return (
    (await getJson<Establishment[]>(
      `/api/directory/establishments/search${buildSearchQuery(filters)}`,
      signal,
    )) ?? []
  )
}

/** Devuelve null si el establecimiento no existe o está inactivo (404). */
export async function getEstablishment(
  id: string,
  signal?: AbortSignal,
): Promise<Establishment | null> {
  return getJson<Establishment>(`/api/directory/establishments/${id}`, signal)
}