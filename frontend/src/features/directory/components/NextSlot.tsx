import { useCallback } from 'react'
import { useApiData } from '../../../lib/useApiData'
import { nextAvailability } from '../../professionals/api'
import type { ServerFilters } from '../searchFilters'

export function useNextAvailability({ localityId, specialtyId, coverageId, establishmentId }: ServerFilters) {
  return useApiData(useCallback(
    (signal: AbortSignal) => nextAvailability({ localityId, specialtyId, coverageId, establishmentId }, signal),
    [localityId, specialtyId, coverageId, establishmentId],
  )).state
}

const formatter = new Intl.DateTimeFormat('es-AR', {
  timeZone: 'America/Argentina/Buenos_Aires', dateStyle: 'short', timeStyle: 'short', hourCycle: 'h23',
})

export function NextSlot({ state, id }: { state: ReturnType<typeof useNextAvailability>; id: string }) {
  const next = state.status === 'success' ? state.data?.[id] : undefined
  return (
    <p className="text-body-sm font-semibold text-light-secondary">
      {state.status === 'loading' ? 'Consultando turnos…'
        : next === undefined || (next !== null && !Number.isFinite(Date.parse(next))) ? 'No se pudo consultar la disponibilidad.'
        : next === null ? 'Sin turnos en los próximos 14 días.'
        : 'Próximo turno disponible: ' + formatter.format(new Date(next)) + ' (Argentina)'}
    </p>
  )
}
