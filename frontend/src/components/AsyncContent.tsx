import type { ReactNode } from 'react'
import type { AsyncState } from '../lib/useApiData'

interface AsyncContentProps<T> {
  state: AsyncState<T>
  onRetry: () => void
  /** Define cuándo el resultado se considera "vacío". */
  isEmpty: (data: T) => boolean
  emptyMessage: string
  /** Solo se ejecuta cuando hay datos. */
  children: (data: T) => ReactNode
}

/** Resuelve en un solo lugar los tres estados: carga, vacío y error. */
export function AsyncContent<T>({
  state,
  onRetry,
  isEmpty,
  emptyMessage,
  children,
}: AsyncContentProps<T>) {
  if (state.status === 'loading') {
    return (
      <p role="status" className="font-body text-body-md text-light-on-surface-variant">
        Cargando…
      </p>
    )
  }

  if (state.status === 'error') {
    return (
      <div
        role="alert"
        className="rounded-lg border border-light-error bg-light-error-container p-gutter-md text-light-on-error-container"
      >
        <p className="font-body text-body-md">{state.message}</p>
        <button
          type="button"
          onClick={onRetry}
          className="mt-2 px-3 py-1.5 rounded bg-light-error text-light-on-error font-label text-label-lg cursor-pointer"
        >
          Reintentar
        </button>
      </div>
    )
  }

  if (isEmpty(state.data)) {
    return <p className="font-body text-body-md text-light-on-surface-variant">{emptyMessage}</p>
  }

  return <>{children(state.data)}</>
}