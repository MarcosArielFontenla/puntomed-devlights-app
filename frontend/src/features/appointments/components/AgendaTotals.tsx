import { useEffect, useState } from 'react'
import type { AuthSession } from '../../identity/session'

export type AgendaTotalsData = { confirmed: number; cancelled: number }

/** Acepta solo la forma que devuelve el backend: dos enteros no negativos. Cualquier otra cosa es un error. */
export function readTotals(data: unknown): AgendaTotalsData | null {
  if (typeof data !== 'object' || data === null) return null
  const { confirmed, cancelled } = data as Record<string, unknown>
  if (typeof confirmed !== 'number' || typeof cancelled !== 'number') return null
  if (!Number.isInteger(confirmed) || !Number.isInteger(cancelled) || confirmed < 0 || cancelled < 0) return null
  return { confirmed, cancelled }
}

/** Presentacional: muestra ambos totales (un día vacío muestra ceros). */
export function TotalsView({ totals }: { totals: AgendaTotalsData }) {
  return (
    <div aria-label="Totales del día" className="flex flex-wrap items-center gap-gutter-sm">
      <p className="inline-flex items-center gap-1.5 rounded-full bg-success-container px-3.5 py-1.5 font-label text-label-md text-on-success-container">
        <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
          check_circle
        </span>
        <span>
          Confirmados: <strong className="tabular-nums font-semibold">{totals.confirmed}</strong>
        </span>
      </p>
      <p className="inline-flex items-center gap-1.5 rounded-full bg-light-error-container px-3.5 py-1.5 font-label text-label-md text-light-on-error-container">
        <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
          cancel
        </span>
        <span>
          Cancelados: <strong className="tabular-nums font-semibold">{totals.cancelled}</strong>
        </span>
      </p>
    </div>
  )
}

/**
 * Totales de turnos confirmados y cancelados de mi agenda en el día.
 * Consulta /api/appointments/me/agenda/totals: el backend toma al profesional autenticado,
 * por eso solo se manda la fecha. La página lo monta con `key` (usuario, día, versión): al cambiar
 * cualquiera de ellos se remonta y vuelve a "cargando", así nunca se ven cifras de otra fecha o cuenta.
 */
export function AgendaTotals({ session, day }: { session: AuthSession; day: string }) {
  const [totals, setTotals] = useState<AgendaTotalsData | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      const response = await session.authorizedFetch(
        '/api/appointments/me/agenda/totals?date=' + encodeURIComponent(day), {}, controller.signal)
      if (!response.ok) throw new Error('totals')
      const read = readTotals(await response.json())
      if (!read) throw new Error('totals')
      if (!controller.signal.aborted) setTotals(read)
    }
    load().catch(() => {
      if (!controller.signal.aborted) setFailed(true)
    })
    return () => controller.abort()
  }, [session, day])

  if (failed) return <p role="alert" className="font-body text-body-sm text-light-error">No pudimos cargar los totales.</p>
  if (!totals) return <p role="status" className="font-body text-body-sm text-light-on-surface-variant">Cargando totales…</p>
  return <TotalsView totals={totals} />
}