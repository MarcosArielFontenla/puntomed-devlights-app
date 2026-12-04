const baseUrl = import.meta.env.VITE_API_BASE_URL ?? (import.meta.env.DEV ? 'http://localhost:5080' : '')

export type PublicProfessionalProfile = {
  id: string
  fullName: string
  contact: string
  acceptsPrivateCare: boolean
  specialty: { id: string; name: string }
  establishment: {
    id: string
    name: string
    address: string
    contact: string
    location: { id: string; name: string }
    province: string
  }
  coverages: Array<{ id: string; name: string }>
}

export class ApiError extends Error {
  constructor(public readonly status: number) {
    super(`HTTP ${status}`)
    this.name = 'ApiError'
  }
}

export async function getProfessionalProfile(id: string, signal?: AbortSignal): Promise<PublicProfessionalProfile> {
  const response = await fetch(`${baseUrl.replace(/\/$/, '')}/api/professionals/${encodeURIComponent(id)}`, {
    cache: 'no-store',
    signal,
  })
  if (!response.ok) throw new ApiError(response.status)

  return response.json() as Promise<PublicProfessionalProfile>
}

export async function checkHealth(signal?: AbortSignal): Promise<void> {
  const timeout = AbortSignal.timeout(8000)
  const response = await fetch(`${baseUrl.replace(/\/$/, '')}/health`, {
    cache: 'no-store',
    signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
  })
  if (!response.ok) throw new Error(`HTTP ${response.status}`)

  const body = await response.json()
  if (body?.status !== 'ok') throw new Error('Respuesta de health inesperada')
}

/** Error de la API con el status HTTP, para poder distinguir casos. */
export class ApiError extends Error {
  status?: number

  constructor(message: string, status?: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

/**
 * GET genérico que devuelve JSON.
 * - 404 => devuelve null (el recurso no existe o está inactivo).
 * - Otro fallo => lanza ApiError con un mensaje entendible para el usuario.
 */
export async function getJson<T>(path: string, signal?: AbortSignal): Promise<T | null> {
  let response: Response

  try {
    response = await fetch(`${baseUrl.replace(/\/$/, '')}${path}`, {
      signal,
      headers: { Accept: 'application/json' },
    })
  } catch (error) {
    // Una cancelación (el usuario cambió de pantalla) no es un error para mostrar
    if (signal?.aborted) throw error
    throw new ApiError('No pudimos conectarnos con el servidor.')
  }

  if (response.status === 404) return null

  if (!response.ok) {
    throw new ApiError('El servidor respondió con un error. Intentá de nuevo.', response.status)
  }

  return (await response.json()) as T
}
