import { useCallback, useEffect, useState } from 'react'

/** Los tres estados posibles de una consulta a la API. */
export type AsyncState<T> =
  | { status: 'loading' }
  | { status: 'success'; data: T }
  | { status: 'error'; message: string }

/**
 * Ejecuta `fetcher` al montar y devuelve { state, retry }.
 * IMPORTANTE: `fetcher` debe ser estable (función de módulo o useCallback);
 * si no, la consulta se repetiría en cada render.
 * La petición se cancela al desmontar el componente.
 */
export function useApiData<T>(fetcher: (signal: AbortSignal) => Promise<T>) {
  const [state, setState] = useState<AsyncState<T>>({ status: 'loading' })
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()

    fetcher(controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) setState({ status: 'success', data })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        setState({
          status: 'error',
          message: error instanceof Error ? error.message : 'Ocurrió un error inesperado.',
        })
      },
    )

    return () => controller.abort()
  }, [fetcher, attempt])

  // "Reintentar": vuelve a "cargando" y dispara de nuevo el efecto
  const retry = useCallback(() => {
    setState({ status: 'loading' })
    setAttempt((value) => value + 1)
  }, [])

  return { state, retry }
}