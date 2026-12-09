import { useCallback } from 'react'
import { Link, useLocation } from 'react-router'
import { AsyncContent } from '../../../components/AsyncContent'
import { useApiData } from '../../../lib/useApiData'
import { usePageTitle } from '../../../lib/usePageTitle'
import { getLocalities, getSpecialties, searchEstablishments } from '../api'
import { CenterCard } from '../components/CenterCard'
import { SearchFiltersForm } from '../components/SearchFiltersForm'
import { filterCenters } from '../presentation'
import { resolveSpecialty } from '../searchFilters'
import { useSearchFilters } from '../useSearchFilters'

/**
 * Búsqueda pública de centros médicos con filtros combinables: nombre, localidad y especialidad.
 * Localidad y especialidad se consultan en la API; el nombre se filtra en pantalla.
 * Comparte filtros y URL (?q=&loc=&esp=) con la búsqueda de profesionales.
 */
export function CentersPage() {
  usePageTitle('Centros médicos')

  const { filters, updateFilter, resetFilters } = useSearchFilters()
  const { search } = useLocation() // para conservar los filtros al pasar a la búsqueda de profesionales

  const localities = useApiData(getLocalities)
  const specialties = useApiData(getSpecialties)

  const hasFilters = Boolean(filters.query || filters.localityId || filters.specialtyName)

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <div className="flex flex-col gap-gutter-md mb-gutter-xl">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-gutter-sm">
          <h1 className="font-headline text-headline-lg text-light-primary">
            Centros médicos en catálogo
          </h1>
          <Link
            to={`/profesionales${search}`}
            className="inline-flex items-center gap-1.5 font-label text-label-lg text-light-secondary hover:underline self-start md:self-auto"
          >
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              person_search
            </span>
            <span>Buscar por profesional</span>
          </Link>
        </div>

        <SearchFiltersForm
          filters={filters}
          localities={localities.state.status === 'success' ? localities.state.data : []}
          specialties={specialties.state.status === 'success' ? specialties.state.data : []}
          nameLabel="Nombre del centro"
          namePlaceholder="Ej. Clínica Demo..."
          onChange={updateFilter}
          onReset={resetFilters}
        />
      </div>

      {/* Se espera al catálogo de especialidades para poder traducir ?esp=<nombre> a su id */}
      <AsyncContent
        state={specialties.state}
        onRetry={specialties.retry}
        isEmpty={() => false}
        emptyMessage=""
      >
        {(catalog) => {
          const selection = resolveSpecialty(catalog, filters.specialtyName)

          // La URL pide una especialidad que no existe (o está inactiva): no hay nada que buscar
          if (selection.kind === 'unknown') {
            return (
              <EmptyResults
                title={`No encontramos la especialidad “${filters.specialtyName}”`}
                onReset={resetFilters}
              />
            )
          }

          const specialtyId = selection.kind === 'found' ? selection.id : ''

          return (
            // key = filtros que van al backend: al cambiarlos el componente se remonta y vuelve a
            // "cargando", así nunca se ven resultados viejos mientras llegan los nuevos.
            <CentersResults
              key={`${filters.localityId}|${specialtyId}`}
              localityId={filters.localityId}
              specialtyId={specialtyId}
              query={filters.query}
              hasFilters={hasFilters}
              onReset={resetFilters}
            />
          )
        }}
      </AsyncContent>
    </main>
  )
}

interface CentersResultsProps {
  localityId: string
  specialtyId: string
  query: string
  hasFilters: boolean
  onReset: () => void
}

/** Consulta la API con localidad + especialidad y muestra carga, error, vacío o resultados. */
function CentersResults({ localityId, specialtyId, query, hasFilters, onReset }: CentersResultsProps) {
  // useCallback mantiene estable el fetcher mientras no cambien los filtros (lo exige useApiData)
  const fetcher = useCallback(
    (signal: AbortSignal) => searchEstablishments({ localityId, specialtyId }, signal),
    [localityId, specialtyId],
  )
  const { state, retry } = useApiData(fetcher)

  return (
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {(centers) => {
        // No hay centros y no se filtró nada: el catálogo todavía está vacío
        if (centers.length === 0 && !hasFilters) {
          return (
            <p className="font-body text-body-md text-light-on-surface-variant">
              Todavía no hay centros médicos disponibles.
            </p>
          )
        }

        // El texto libre se aplica acá; la localidad ya vino filtrada desde la API
        const visible = filterCenters(centers, query, localityId)

        if (visible.length === 0) {
          return <EmptyResults title="No encontramos centros médicos con esos filtros" onReset={onReset} />
        }

        return (
          <>
            <p className="font-body text-body-md text-light-on-surface-variant mb-gutter-md">
              Mostrando{' '}
              <span className="tabular-nums font-semibold text-light-on-surface">{visible.length}</span>{' '}
              centros habilitados.
            </p>
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-gutter-lg items-stretch">
              {visible.map((center) => (
                <CenterCard key={center.id} center={center} />
              ))}
            </div>
          </>
        )
      }}
    </AsyncContent>
  )
}

/** Estado "sin resultados" con acción para limpiar los filtros. */
function EmptyResults({ title, onReset }: { title: string; onReset: () => void }) {
  return (
    <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-3">
      <span
        className="material-symbols-outlined text-[36px] text-light-on-surface-variant"
        aria-hidden="true"
      >
        search_off
      </span>
      <h2 className="font-headline text-title-lg text-light-primary">{title}</h2>
      <p className="font-body text-body-md text-light-on-surface-variant">
        Probá otra localidad o especialidad, o limpiá la búsqueda.
      </p>
      <button
        type="button"
        onClick={onReset}
        className="mt-1 px-4 py-2 rounded border border-light-outline-variant bg-transparent text-light-primary font-label text-label-lg hover:bg-soft-blue cursor-pointer"
      >
        Limpiar filtros
      </button>
    </div>
  )
}