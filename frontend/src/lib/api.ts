const baseUrl = import.meta.env.VITE_API_BASE_URL ?? (import.meta.env.DEV ? 'http://localhost:5080' : '')

export function apiUrl(path: string) {
  return `${baseUrl.replace(/\/$/, '')}${path}`
}

export async function checkHealth(signal?: AbortSignal): Promise<void> {
  const timeout = AbortSignal.timeout(8000)
  const response = await fetch(apiUrl('/health'), {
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
    response = await fetch(apiUrl(path), {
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
