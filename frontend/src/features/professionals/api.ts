import { ApiError, getJson } from '../../lib/api'
import type { PublicProfessionalProfile } from './types'

export { ApiError }

export async function fetchProfessionalProfile(
  id: string,
  signal?: AbortSignal,
): Promise<PublicProfessionalProfile | null> {
  return getJson<PublicProfessionalProfile>(`/api/professionals/${encodeURIComponent(id)}`, signal)
}
