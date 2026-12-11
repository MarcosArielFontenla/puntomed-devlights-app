import { resolveSpecialty, type SearchFilterValues } from '../searchFilters'
import type { FilterKey } from '../useSearchFilters'
import type { CatalogItem, Locality } from '../types'

interface SearchFiltersFormProps {
  filters: SearchFilterValues
  localities: Locality[]
  specialties: CatalogItem[]
  coverages?: CatalogItem[]
  nameLabel: string
  namePlaceholder: string
  /** Muestra el selector de cobertura (solo tiene sentido en la búsqueda de profesionales). */
  showCoverageFilter?: boolean
  /** Muestra la casilla "guardia de 24 hs" (solo tiene sentido en la búsqueda de centros). */
  showEmergencyFilter?: boolean
  onChange: (key: FilterKey, value: string) => void
  onReset: () => void
}

const fieldClass =
  'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none'

/**
 * Filtros combinables: nombre (texto), localidad, especialidad y, en centros, guardia de 24 hs.
 * Lo usan la búsqueda de profesionales y la de centros, así ambos recorridos se ven y
 * se comportan igual.
 */
export function SearchFiltersForm({
  filters,
  localities,
  specialties,
  coverages = [],
  nameLabel,
  namePlaceholder,
  showCoverageFilter = false,
  showEmergencyFilter = false,
  onChange,
  onReset,
}: SearchFiltersFormProps) {
  const hasFilters = Boolean(
    filters.query ||
      filters.localityId ||
      filters.specialtyName ||
      (showCoverageFilter && filters.coverageId) ||
      (showEmergencyFilter && filters.emergency24h),
  )

  // Si la URL trae una especialidad que no existe, el select la muestra como no disponible
  // en lugar de aparentar "Todas" (evita confundir al usuario).
  const unknownSpecialty = resolveSpecialty(specialties, filters.specialtyName).kind === 'unknown'
  // Mientras el catálogo carga (lista vacía) no se marca como desconocida.
  const showUnknownOption = unknownSpecialty && specialties.length > 0

  return (
    <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-md grid grid-cols-1 md:grid-cols-12 gap-gutter-sm items-end">
      <div className={showCoverageFilter ? 'md:col-span-3' : 'md:col-span-4'}>
        <label className="flex flex-col gap-1">
          <span className="font-label text-label-md text-light-on-surface">{nameLabel}</span>
          <input
            type="text"
            value={filters.query}
            onChange={(e) => onChange('q', e.target.value)}
            placeholder={namePlaceholder}
            className={fieldClass}
          />
        </label>
      </div>

      <div className="md:col-span-3">
        <label className="flex flex-col gap-1">
          <span id="search-locality" className="font-label text-label-md text-light-on-surface">Localidad</span>
          <select aria-labelledby="search-locality"
            value={filters.localityId}
            onChange={(e) => onChange('loc', e.target.value)}
            className={fieldClass}
          >
            <option value="">Todas las localidades</option>
            {/* Las localidades vienen de la API (solo las activas) */}
            {localities.map((locality) => (
              <option key={locality.id} value={locality.id}>
                {locality.name}, {locality.province}
              </option>
            ))}
          </select>
        </label>
      </div>

      <div className="md:col-span-3">
        <label className="flex flex-col gap-1">
          <span id="search-specialty" className="font-label text-label-md text-light-on-surface">Especialidad</span>
          <select aria-labelledby="search-specialty"
            value={filters.specialtyName}
            onChange={(e) => onChange('esp', e.target.value)}
            className={fieldClass}
          >
            <option value="">Todas las especialidades</option>
            {/* El valor es el NOMBRE: es lo que viaja en la URL (?esp=Cardiología) */}
            {specialties.map((specialty) => (
              <option key={specialty.id} value={specialty.name}>
                {specialty.name}
              </option>
            ))}
            {showUnknownOption && (
              <option value={filters.specialtyName}>{filters.specialtyName} (no disponible)</option>
            )}
          </select>
        </label>
      </div>

      {showCoverageFilter && (
        <div className="md:col-span-3">
          <label className="flex flex-col gap-1">
            <span id="search-coverage" className="font-label text-label-md text-light-on-surface">Cobertura</span>
            <select aria-labelledby="search-coverage"
              value={filters.coverageId}
              onChange={(e) => onChange('cob', e.target.value)}
              className={fieldClass}
            >
              <option value="">Todas las coberturas</option>
              {/* Las coberturas vienen de la API (solo las activas) */}
              {coverages.map((coverage) => (
                <option key={coverage.id} value={coverage.id}>
                  {coverage.name}
                </option>
              ))}
            </select>
          </label>
        </div>
      )}

      <div className={showCoverageFilter ? 'md:col-span-2 md:col-start-11' : 'md:col-span-2'}>
        <button
          type="button"
          onClick={onReset}
          disabled={!hasFilters}
          className="w-full px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer whitespace-nowrap disabled:opacity-50 disabled:cursor-not-allowed"
        >
          Limpiar
        </button>
      </div>

      {showEmergencyFilter && (
        <div className="md:col-span-12">
          <label className="inline-flex items-center gap-2 cursor-pointer">
            <input
              type="checkbox"
              checked={filters.emergency24h}
              onChange={(e) => onChange('guardia', e.target.checked ? '1' : '')}
              className="h-4 w-4 accent-light-secondary"
            />
            <span className="font-label text-label-md text-light-on-surface">
              Solo centros con guardia de 24 hs declarada
            </span>
          </label>
        </div>
      )}
    </div>
  )
}