export type SessionGrant = { token: string; expiresAt: number }

const key = 'puntomed.identity.session'

export function readGrant(): SessionGrant | null {
  try {
    const raw = window.sessionStorage.getItem(key)
    if (raw === null) return null
    const value: unknown = JSON.parse(raw)
    if (!value || typeof value !== 'object' || !('token' in value) || !('expiresAt' in value)) return null
    const { token, expiresAt } = value
    if (typeof token !== 'string' || !/^[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+$/.test(token) ||
      typeof expiresAt !== 'number' || !Number.isSafeInteger(expiresAt)) return null
    return { token, expiresAt }
  } catch {
    return null
  }
}

export function writeGrant(grant: SessionGrant | null) {
  try {
    if (grant) window.sessionStorage.setItem(key, JSON.stringify(grant))
    else window.sessionStorage.removeItem(key)
  } catch {
    // La sesión en memoria sigue disponible si el navegador restringe el almacenamiento.
  }
}
