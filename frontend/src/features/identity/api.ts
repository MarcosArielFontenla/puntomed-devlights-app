import { apiUrl } from '../../lib/api'

export const roleNavigation = {
  Patient: { label: 'Paciente', destination: '/centros' },
  Professional: { label: 'Mi perfil profesional', destination: '/mi-perfil' },
  Admin: { label: 'Administración', destination: '/admin' },
} as const

export type Role = keyof typeof roleNavigation
export type CurrentUser = { userId: string; role: Role; patientId: string | null }
export type Credentials = { email: string; password: string }
export type Registration = Credentials & { displayName: string }
export type Field = keyof Registration

const validationText: Record<Field, string> = {
  displayName: 'Ingresá un nombre de hasta 100 caracteres.',
  email: 'Ingresá un correo electrónico válido de hasta 256 caracteres.',
  password: 'Revisá la longitud de la contraseña.',
}

export class IdentityError extends Error {
  constructor(
    message: string,
    readonly status?: number,
    readonly fields: Partial<Record<Field, string>> = {},
    readonly retryAt?: number,
  ) {
    super(message)
    this.name = 'IdentityError'
  }
}

function retryTime(value: string | null) {
  if (!value) return undefined
  const time = /^\d+$/.test(value)
    ? Date.now() + Number(value) * 1000
    : value.endsWith(' GMT') ? Date.parse(value) : NaN
  return Number.isFinite(time) ? time : undefined
}

async function request(path: string, init: RequestInit, signal: AbortSignal) {
  let response: Response
  try {
    response = await fetch(apiUrl(path), {
      ...init,
      cache: 'no-store',
      credentials: 'omit',
      redirect: 'error',
      signal: AbortSignal.any([signal, AbortSignal.timeout(10000)]),
    })
  } catch (error) {
    if (signal.aborted) throw error
    throw new IdentityError('No pudimos conectarnos con el servidor. Intentá de nuevo.')
  }
  if (response.ok) return response

  const status = response.status
  if (status === 400) {
    const body: { errors?: Record<string, unknown> } | null = await response.json().catch(() => null)
    const fields: Partial<Record<Field, string>> = {}
    for (const field of Object.keys(validationText) as Field[]) {
      if (Array.isArray(body?.errors?.[field])) {
        fields[field] = field === 'password'
          ? path.endsWith('/register')
            ? 'Usá entre 15 y 128 caracteres.'
            : 'Ingresá una contraseña de hasta 128 caracteres.'
          : validationText[field]
      }
    }
    throw new IdentityError('Revisá los datos enviados.', status, fields)
  }
  if (status === 401) {
    throw new IdentityError(path.endsWith('/login')
      ? 'El correo o la contraseña no son válidos.'
      : 'Tu sesión terminó. Volvé a ingresar.', status)
  }
  if (status === 403) throw new IdentityError('No tenés permiso para acceder a este recurso.', status)
  if (status === 409) {
    const message = 'El correo ya está registrado.'
    throw new IdentityError(message, status, { email: message })
  }
  if (status === 413) throw new IdentityError('La solicitud supera el máximo de 8 KiB.', status)
  if (status === 429) {
    throw new IdentityError('Hiciste demasiados intentos. Esperá un momento y volvé a intentar.',
      status, {}, retryTime(response.headers.get('Retry-After')) ?? Date.now() + 60000)
  }
  throw new IdentityError('El servicio no está disponible en este momento. Intentá más tarde.', status)
}

function post(body: Registration | Credentials): RequestInit {
  return {
    method: 'POST',
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  }
}

export async function registerPatient({ displayName, email, password }: Registration, signal: AbortSignal) {
  await request('/api/auth/register', post({ displayName, email, password }), signal)
}

export async function login({ email, password }: Credentials, signal: AbortSignal) {
  const response = await request('/api/auth/login', post({ email, password }), signal)
  const data = await response.json().catch(() => null)
  const expiresAt = typeof data?.expiresAtUtc === 'string' ? Date.parse(data.expiresAtUtc) : NaN
  if (data?.tokenType !== 'Bearer' || typeof data.accessToken !== 'string' || !data.accessToken ||
    !Number.isFinite(expiresAt) || expiresAt <= Date.now()) {
    throw new IdentityError('No pudimos iniciar la sesión. Intentá de nuevo.')
  }
  return { token: data.accessToken as string, expiresAt }
}

export async function getCurrentUser(token: string, signal: AbortSignal): Promise<CurrentUser> {
  const response = await request('/api/auth/me', {
    headers: { Accept: 'application/json', Authorization: `Bearer ${token}` },
  }, signal)
  const data = await response.json().catch(() => null)
  if (typeof data?.userId !== 'string' || typeof data.role !== 'string' ||
    !Object.hasOwn(roleNavigation, data.role) ||
    (data.patientId !== null && typeof data.patientId !== 'string')) {
    throw new IdentityError('No pudimos verificar la sesión. Intentá de nuevo.')
  }
  return { userId: data.userId, role: data.role, patientId: data.patientId }
}
