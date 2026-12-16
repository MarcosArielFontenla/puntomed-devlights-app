import { ApiError, getJson } from '../../lib/api'
import { IdentityError } from '../identity/api'
import type { AuthSession } from '../identity/session'
import type {
  MyProfessionalProfile,
  PublicAvailability,
  PublicProfessionalProfile,
  UpdateMyProfessionalProfileRequest,
} from './types'

import { buildSearchQuery, type ServerFilters } from '../directory/searchFilters'

type SearchProfile = Pick<
  PublicProfessionalProfile,
  'id' | 'name' | 'acceptsPrivateCare' | 'specialty' | 'establishment' | 'coverages'
>

export async function nextAvailability(filters: ServerFilters, signal: AbortSignal) {
  return await getJson<Record<string, string | null>>('/api/professionals/next-availability' + buildSearchQuery(filters), signal)
}

export async function searchProfessionals(filters: ServerFilters, signal?: AbortSignal): Promise<SearchProfile[]> {
  return (await getJson<SearchProfile[]>('/api/professionals/search' + buildSearchQuery(filters), signal)) ?? []
}

export { ApiError }

export type ProfessionalProfileField =
  | 'contact'
  | 'specialtyId'
  | 'establishmentId'
  | 'modalities'

export class ProfessionalApiError extends Error {
  constructor(
    message: string,
    readonly status?: number,
    readonly fields: Partial<Record<ProfessionalProfileField, string>> = {},
  ) {
    super(message)
    this.name = 'ProfessionalApiError'
  }
}

const validationMessages: Record<ProfessionalProfileField, string> = {
  contact: 'Ingresá un dato de contacto válido de hasta 150 caracteres.',
  specialtyId: 'Seleccioná una especialidad activa del catálogo.',
  establishmentId: 'Seleccioná un establecimiento activo del catálogo.',
  modalities: 'Seleccioná al menos una cobertura activa o habilitá la atención particular.',
}

function mapValidationFields(
  errors: Record<string, unknown> | undefined,
): Partial<Record<ProfessionalProfileField, string>> {
  if (!errors || typeof errors !== 'object') return {}
  const normalizedKeys = new Set(Object.keys(errors).map((key) => key.toLowerCase()))
  const fields: Partial<Record<ProfessionalProfileField, string>> = {}

  if (normalizedKeys.has('contact')) fields.contact = validationMessages.contact
  if (normalizedKeys.has('specialtyid')) fields.specialtyId = validationMessages.specialtyId
  if (normalizedKeys.has('establishmentid')) fields.establishmentId = validationMessages.establishmentId
  if (normalizedKeys.has('acceptsprivatecare') || normalizedKeys.has('coverageids')) {
    fields.modalities = validationMessages.modalities
  }
  return fields
}

function isMyProfessionalProfile(data: unknown): data is MyProfessionalProfile {
  if (!data || typeof data !== 'object' || Array.isArray(data)) return false
  const candidate = data as Record<string, unknown>
  return (
    typeof candidate.id === 'string' &&
    typeof candidate.name === 'string' &&
    typeof candidate.contact === 'string' &&
    typeof candidate.acceptsPrivateCare === 'boolean' &&
    typeof candidate.isPublished === 'boolean' &&
    typeof candidate.specialty === 'object' &&
    candidate.specialty !== null &&
    typeof candidate.establishment === 'object' &&
    candidate.establishment !== null &&
    Array.isArray(candidate.coverages)
  )
}

async function parseProfessionalResponse(response: Response): Promise<MyProfessionalProfile> {
  if (response.ok) {
    const data: unknown = await response.json().catch(() => null)
    if (!isMyProfessionalProfile(data)) {
      throw new ProfessionalApiError('No pudimos leer los datos del perfil profesional.')
    }
    return data
  }

  const status = response.status
  if (status === 400) {
    const body = (await response.json().catch(() => null)) as { errors?: Record<string, unknown> } | null
    const fields = mapValidationFields(body?.errors)
    throw new ProfessionalApiError(
      fields.modalities && Object.keys(fields).length === 1
        ? fields.modalities
        : 'Revisá los datos ingresados antes de guardar.',
      status,
      fields,
    )
  }
  if (status === 401) {
    throw new ProfessionalApiError('Tu sesión terminó. Volvé a ingresar.', status)
  }
  if (status === 403) {
    throw new ProfessionalApiError('No tenés permiso para acceder a este recurso.', status)
  }
  if (status === 404) {
    throw new ProfessionalApiError('No encontramos un perfil profesional activo asociado a tu cuenta.', status)
  }
  throw new ProfessionalApiError('No pudimos completar la solicitud. Intentá nuevamente más tarde.', status)
}

async function sendAuthorized(
  session: AuthSession,
  init: RequestInit,
  signal?: AbortSignal,
): Promise<MyProfessionalProfile> {
  try {
    const response = await session.authorizedFetch('/api/professionals/me', init, signal)
    return await parseProfessionalResponse(response)
  } catch (error) {
    if (error instanceof ProfessionalApiError) throw error
    if (error instanceof IdentityError) {
      throw new ProfessionalApiError(error.message, error.status)
    }
    if (signal?.aborted || (error instanceof DOMException && error.name === 'AbortError')) {
      throw error
    }
    throw new ProfessionalApiError('No pudimos conectarnos con el servidor. Intentá de nuevo.')
  }
}

export async function fetchProfessionalProfile(
  id: string,
  signal?: AbortSignal,
): Promise<PublicProfessionalProfile | null> {
  return getJson<PublicProfessionalProfile>(`/api/professionals/${encodeURIComponent(id)}`, signal)
}

export async function fetchProfessionalAvailability(
  id: string,
  signal?: AbortSignal,
): Promise<PublicAvailability | null> {
  return getJson<PublicAvailability>(
    `/api/professionals/${encodeURIComponent(id)}/availability`,
    signal,
  )
}

export async function fetchMyProfessionalProfile(
  session: AuthSession,
  signal?: AbortSignal,
): Promise<MyProfessionalProfile> {
  return sendAuthorized(session, { method: 'GET' }, signal)
}

export async function updateMyProfessionalProfile(
  session: AuthSession,
  payload: UpdateMyProfessionalProfileRequest,
  signal?: AbortSignal,
): Promise<MyProfessionalProfile> {
  return sendAuthorized(
    session,
    {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    },
    signal,
  )
}
