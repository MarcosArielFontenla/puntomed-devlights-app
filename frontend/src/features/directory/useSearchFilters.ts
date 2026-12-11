import { useSearchParams } from 'react-router'
import { readFilters, type SearchFilterValues } from './searchFilters'

export type FilterKey = 'q' | 'loc' | 'esp' | 'cob' | 'guardia'

/**
 * Mantiene los filtros en la URL (?q=...&loc=...&esp=...&cob=...&guardia=1). Así la búsqueda se puede compartir,
 * el botón "atrás" funciona y los enlaces del inicio y de las fichas llegan con filtros aplicados.
 * Lo comparten la búsqueda de profesionales y la de centros: al pasar de una a otra se conservan.
 */
export function useSearchFilters() {
  const [searchParams, setSearchParams] = useSearchParams()
  const filters: SearchFilterValues = readFilters(searchParams)

  // Cambia UN filtro sin tocar los demás (por eso son combinables).
  const updateFilter = (key: FilterKey, value: string) => {
    setSearchParams(
      (previous) => {
        const next = new URLSearchParams(previous)
        if (value) next.set(key, value)
        else next.delete(key)
        return next
      },
      { replace: true }, // no llena el historial en cada cambio
    )
  }

  const resetFilters = () => setSearchParams({}, { replace: true })

  return { filters, updateFilter, resetFilters }
}