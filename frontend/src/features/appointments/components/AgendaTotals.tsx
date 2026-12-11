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
  const box = 'rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2'
  return (
    <div aria-label="Totales del día" className="flex flex-wrap gap-3">
      <p className={box}>
        Confirmados: <strong className="tabular-nums text-light-primary">{totals.confirmed}</strong>
      </p>
      <p className={box}>
        Cancelados: <strong className="tabular-nums text-light-primary">{totals.cancelled}</strong>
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

  if (failed) return <p role="alert">No pudimos cargar los totales.</p>
  if (!totals) return <p role="status">Cargando totales…</p>
  return <TotalsView totals={totals} />
}