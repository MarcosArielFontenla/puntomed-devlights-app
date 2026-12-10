import type { AuthSession } from '../../identity/session'

export type Catalog = 'specialties' | 'localities' | 'coverages' | 'establishments'
export type CatalogItem = { id: string; name: string; isActive: boolean }
export type Locality = CatalogItem & { province: string }
export type Establishment = CatalogItem & {
  address: string; phone: string; email: string | null; localityId: string; hasEmergency24h: boolean
}
export type Entry = CatalogItem | Locality | Establishment
export type Catalogs = { specialties: CatalogItem[]; coverages: CatalogItem[]; localities: Locality[]; establishments: Establishment[] }

const base = '/api/admin/directory'

export async function listCatalogs(session: AuthSession, signal: AbortSignal): Promise<Catalogs> {
  const response = await session.authorizedFetch(base, {}, signal)
  if (!response.ok) throw new Error('No pudimos cargar los catálogos.')
  const data = await response.json()
  if (!data || !['specialties', 'coverages', 'localities', 'establishments'].every(key => Array.isArray(data[key]))) {
    throw new Error('No pudimos leer los datos del directorio.')
  }
  return data
}

export async function writeCatalog(session: AuthSession, catalog: Catalog, id: string | undefined,
  change: Record<string, string | boolean | null>, signal: AbortSignal) {
  const statusChange = 'isActive' in change
  const path = base + '/' + catalog + (id ? '/' + encodeURIComponent(id) : '') + (statusChange ? '/status' : '')
  const response = await session.authorizedFetch(path, {
    method: statusChange ? 'PATCH' : id ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(change),
  }, signal)
  if (response.ok) return
  if (response.status === 409) throw new Error('Ya existe un registro con esos datos en el catálogo.')
  if (response.status === 404) throw new Error('No encontramos el registro. Actualizá el listado.')
  if (response.status === 403) throw new Error('Tu cuenta no tiene permiso para administrar el directorio.')
  if (response.status === 400) {
    const problem = await response.json().catch(() => null)
    throw new Error(problem?.title === 'Seleccioná una localidad activa.' ? problem.title : 'Revisá los campos del formulario.')
  }
  throw new Error('No pudimos guardar los cambios. Volvé a intentarlo.')
}