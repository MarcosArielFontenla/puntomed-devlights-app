import type { AuthSession } from '../identity/session'

export interface AdminProfessional {
  id: string
  name: string
  registrationNumber?: string | null
  jurisdiction?: string | null
  specialty: { id: string; name: string | null }
  establishment: { id: string; name: string | null }
  isPublished: boolean
  isActive: boolean
}

const path = '/api/admin/professionals'

async function checkResponse(response: Response) {
  if (response.ok) return
  if (response.status === 403) throw new Error('Necesitás una cuenta de administración.')
  if (response.status === 401) throw new Error('Tu sesión terminó. Volvé a ingresar.')
  if (response.status === 404) throw new Error('No se encontró el perfil profesional.')
  if (response.status === 409) {
    const problem = await response.json().catch(() => null)
    throw new Error(typeof problem?.detail === 'string' ? problem.detail : 'Revisá las referencias del perfil antes de publicarlo.')
  }
  throw new Error('No pudimos completar la solicitud. Intentá de nuevo.')
}

export async function listAdminProfessionals(session: AuthSession, signal: AbortSignal): Promise<AdminProfessional[]> {
  const response = await session.authorizedFetch(path, { method: 'GET' }, signal)
  await checkResponse(response)
  return response.json()
}

export async function updateRegistration(session: AuthSession, id: string, data: FormData, signal: AbortSignal) {
  const response = await session.authorizedFetch(path + '/' + encodeURIComponent(id) + '/registration', {
    method: 'PUT', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ registrationNumber: data.get('registrationNumber'), jurisdiction: data.get('jurisdiction') }),
  }, signal)
  if (response.status === 400) throw new Error('Revisá la matrícula y la jurisdicción.')
  await checkResponse(response)
}

export async function changePublication(session: AuthSession, id: string, isPublished: boolean, signal: AbortSignal) {
  const response = await session.authorizedFetch(path + '/' + encodeURIComponent(id) + '/publication', {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ isPublished }),
  }, signal)
  await checkResponse(response)
}

export interface CreateProfessionalInput {
  name: string
  email: string
  password: string
  registrationNumber: string
  jurisdiction: string
  contact: string
  specialtyId: string
  establishmentId: string
  acceptsPrivateCare: boolean
  coverageIds: string[]
}

export async function createProfessional(session: AuthSession, input: CreateProfessionalInput, signal: AbortSignal) {
  const response = await session.authorizedFetch(path, {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(input),
  }, signal)
  if (response.status === 400) {
    const problem = await response.json().catch(() => null)
    const first = Object.values(problem?.errors ?? {}).flat()[0]
    throw new Error(typeof first === 'string' ? first : 'Revisá los datos del alta.')
  }
  await checkResponse(response)
  return await response.json() as AdminProfessional
}
