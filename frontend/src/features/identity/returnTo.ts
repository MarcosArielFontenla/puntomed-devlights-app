export function getSafeReturnTo(state: unknown, search: string): string | null {
  const fromState =
    state && typeof state === 'object' && 'returnTo' in state
      ? (state as { returnTo?: unknown }).returnTo
      : undefined
  const candidate = typeof fromState === 'string' ? fromState : new URLSearchParams(search).get('returnTo')
  if (typeof candidate !== 'string' || !candidate.startsWith('/') || candidate.startsWith('//')) {
    return null
  }
  const origin = window.location.origin
  try {
    return new URL(candidate, origin).origin === origin ? candidate : null
  } catch {
    return null
  }
}
