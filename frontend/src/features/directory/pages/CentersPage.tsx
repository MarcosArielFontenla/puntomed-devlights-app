import { Link, useSearchParams } from 'react-router'
import { AsyncContent } from '../../../components/AsyncContent'
import { useApiData } from '../../../lib/useApiData'
import { usePageTitle } from '../../../lib/usePageTitle'
import { getEstablishments, getLocalities } from '../api'
import { CenterCard } from '../components/CenterCard'
import { filterCenters } from '../presentation'

export function CentersPage() {
  usePageTitle('Centros médicos')

  // Los filtros viven en la URL (?q=...&loc=...): se pueden compartir y llegan desde el inicio
  const [searchParams, setSearchParams] = useSearchParams()
  const query = searchParams.get('q') ?? ''
  const localityId = searchParams.get('loc') ?? ''

  const establishments = useApiData(getEstablishments)
  const localities = useApiData(getLocalities)

  const updateFilter = (key: 'q' | 'loc', value: string) => {
    setSearchParams(
      (previous) => {
        const next = new URLSearchParams(previous)
        if (value) next.set(key, value)
        else next.delete(key)
        return next
      },
      { replace: true },
    )
  }

  const resetFilters = () => setSearchParams({}, { replace: true })

  // Cantidad que se muestra en el encabezado
  const visibleCount =
    establishments.state.status === 'success'
      ? filterCenters(establishments.state.data, query, localityId).length
      : 0

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <div className="flex flex-col gap-gutter-md mb-gutter-xl">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-gutter-sm">
          <div>
            <h1 className="font-headline text-headline-lg text-light-primary">
              Centros médicos en catálogo
            </h1>
            {establishments.state.status === 'success' && (
              <p className="font-body text-body-md text-light-on-surface-variant">
                Mostrando{' '}
                <span className="tabular-nums font-semibold text-light-on-surface">
                  {visibleCount}
                </span>{' '}
                centros habilitados.
              </p>
            )}
          </div>
          <Link
            to="/profesionales"
            className="inline-flex items-center gap-1.5 font-label text-label-lg text-light-secondary hover:underline self-start md:self-auto"
          >
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              person_search
            </span>
            <span>Buscar por profesional</span>
          </Link>
        </div>

        {/* Filtros */}
        <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-md grid grid-cols-1 md:grid-cols-12 gap-gutter-sm items-end">
          <div className="md:col-span-5">
            <label className="flex flex-col gap-1">
              <span className="font-label text-label-md text-light-on-surface">
                Nombre del centro
              </span>
              <input
                type="text"
                value={query}
                onChange={(e) => updateFilter('q', e.target.value)}
                placeholder="Ej. Clínica Demo..."
                className="w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none"
              />
            </label>
          </div>

          <div className="md:col-span-5">
            <label className="flex flex-col gap-1">
              <span className="font-label text-label-md text-light-on-surface">Localidad</span>
              <select
                value={localityId}
                onChange={(e) => updateFilter('loc', e.target.value)}
                className="w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 text-body-md text-light-on-surface focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none"
              >
                <option value="">Todas las localidades</option>
                {/* Las localidades vienen de la API (solo las activas) */}
                {localities.state.status === 'success' &&
                  localities.state.data.map((locality) => (
                    <option key={locality.id} value={String(locality.id)}>
                      {locality.name}, {locality.province}
                    </option>
                  ))}
              </select>
            </label>
          </div>

          <div className="md:col-span-2">
            <button
              type="button"
              onClick={resetFilters}
              disabled={!query && !localityId}
              className="w-full px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer whitespace-nowrap disabled:opacity-50 disabled:cursor-not-allowed"
            >
              Limpiar
            </button>
          </div>
        </div>
      </div>

      {/* Listado: carga, vacío y error */}
      <AsyncContent
        state={establishments.state}
        onRetry={establishments.retry}
        isEmpty={(centers) => centers.length === 0}
        emptyMessage="Todavía no hay centros médicos disponibles."
      >
        {(centers) => {
          const visible = filterCenters(centers, query, localityId)

          // Hay centros, pero ninguno coincide con los filtros
          if (visible.length === 0) {
            return (
              <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-3">
                <span
                  className="material-symbols-outlined text-[36px] text-light-on-surface-variant"
                  aria-hidden="true"
                >
                  search_off
                </span>
                <h2 className="font-headline text-title-lg text-light-primary">
                  No encontramos centros médicos con esos filtros
                </h2>
                <p className="font-body text-body-md text-light-on-surface-variant">
                  Probá otra localidad o limpiá la búsqueda.
                </p>
                <button
                  type="button"
                  onClick={resetFilters}
                  className="mt-1 px-4 py-2 rounded border border-light-outline-variant bg-transparent text-light-primary font-label text-label-lg hover:bg-soft-blue cursor-pointer"
                >
                  Limpiar filtros
                </button>
              </div>
            )
          }

          return (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-gutter-lg items-stretch">
              {visible.map((center) => (
                <CenterCard key={center.id} center={center} />
              ))}
            </div>
          )
        }}
      </AsyncContent>
    </main>
  )
}