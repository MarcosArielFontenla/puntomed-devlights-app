const baseUrl = import.meta.env.VITE_API_BASE_URL ?? (import.meta.env.DEV ? 'http://localhost:5080' : '')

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
