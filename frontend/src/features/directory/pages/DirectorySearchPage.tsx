import { NextSlot, useNextAvailability } from '../components/NextSlot'
import { useCallback, useState } from 'react'
import { Link, useLocation } from 'react-router'
import { AsyncContent } from '../../../components/AsyncContent'
import { ImageWithFallback } from '../../../components/ImageWithFallback'
import { useApiData } from '../../../lib/useApiData'
import { usePageTitle } from '../../../lib/usePageTitle'
import { getCoverages, getLocalities, getSpecialties, searchEstablishments } from '../api'
import { CenterCard } from '../components/CenterCard'
import { CenterMapPanel } from '../components/CenterMapPanel'
import { EmergencyNotice } from '../components/EmergencyDeclaration'
import { SearchFiltersForm } from '../components/SearchFiltersForm'
import { filterCenters } from '../presentation'
import { searchProfessionals } from '../../professionals/api'
import { matchesName, resolveSpecialty } from '../searchFilters'
import { useSearchFilters } from '../useSearchFilters'

/**
 * Búsqueda pública de profesionales y centros médicos por nombre, localidad y especialidad.
 * Localidad y especialidad se consultan en la API; el nombre se filtra en pantalla.
 * Comparte filtros y URL (?q=&loc=&esp=) con la búsqueda de profesionales.
 */
export function DirectorySearchPage({ kind }: { kind: 'centers' | 'professionals' }) {
  const professionals = kind === 'professionals'
  const title = professionals ? 'Buscar profesionales' : 'Centros médicos en catálogo'
  usePageTitle(title)

  const { filters, updateFilter, resetFilters } = useSearchFilters()
  const [mapOpen, setMapOpen] = useState(false)
  const { search } = useLocation() // para conservar los filtros al pasar a la búsqueda de profesionales

  const localities = useApiData(getLocalities)
  const specialties = useApiData(getSpecialties)
  const coveragesFetcher = useCallback(
    (signal: AbortSignal) => (professionals ? getCoverages(signal) : Promise.resolve([])),
    [professionals],
  )
  const coverages = useApiData(coveragesFetcher)

  // La cobertura solo existe en profesionales; la guardia de 24 hs solo en centros
  const coverageId = professionals ? filters.coverageId : ''
  const emergency24h = !professionals && filters.emergency24h
  const hasFilters = Boolean(filters.query || filters.localityId || filters.specialtyName || coverageId || emergency24h)

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <div className="flex flex-col gap-gutter-md mb-gutter-xl">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-gutter-sm">
          <h1 className="font-headline text-headline-lg text-light-primary">
            {title}
          </h1>
          <Link
            to={`${professionals ? '/centros' : '/profesionales'}${search}`}
            className="inline-flex items-center gap-1.5 font-label text-label-lg text-light-secondary hover:underline self-start md:self-auto"
          >
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              {professionals ? 'apartment' : 'person_search'}
            </span>
            <span>{professionals ? 'Buscar por centro médico' : 'Buscar por profesional'}</span>
          </Link>
        </div>

        <SearchFiltersForm
          filters={filters}
          localities={localities.state.status === 'success' ? localities.state.data : []}
          specialties={specialties.state.status === 'success' ? specialties.state.data : []}
          coverages={coverages.state.status === 'success' ? coverages.state.data : []}
          nameLabel={professionals ? "Nombre del profesional" : "Nombre del centro"}
          namePlaceholder={professionals ? "Ej. Sofía" : "Ej. Clínica Demo..."}
          showCoverageFilter={professionals}
          showEmergencyFilter={!professionals}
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

          const Results = professionals ? ProfessionalsResults : CentersResults
          return (
            // key = filtros que van al backend: al cambiarlos el componente se remonta y vuelve a
            // "cargando", así nunca se ven resultados viejos mientras llegan los nuevos.
            <Results
              key={`${filters.localityId}|${specialtyId}|${coverageId}|${emergency24h}`}
              localityId={filters.localityId}
              specialtyId={specialtyId}
              coverageId={coverageId}
              emergency24h={emergency24h}
              query={filters.query}
              hasFilters={hasFilters}
              onReset={resetFilters}
              mapOpen={mapOpen}
              onToggleMap={() => setMapOpen(open => !open)}
            />
          )
        }}
      </AsyncContent>
    </main>
  )
}

interface ResultFilters {
  localityId: string
  specialtyId: string
  coverageId: string
  emergency24h: boolean
  query: string
  hasFilters: boolean
  onReset: () => void
  mapOpen: boolean
  onToggleMap: () => void
}

/** Consulta la API con localidad + especialidad y muestra resultados. */
function CentersResults({
  localityId, specialtyId, emergency24h, query, hasFilters, onReset, mapOpen, onToggleMap,
}: ResultFilters) {
  // useCallback mantiene estable el fetcher mientras no cambien los filtros (lo exige useApiData)
  const fetcher = useCallback(
    (signal: AbortSignal) => searchEstablishments({ localityId, specialtyId, emergency24h }, signal),
    [localityId, specialtyId, emergency24h],
  )
  const { state, retry } = useApiData(fetcher)

  return (
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {(centers) => {
        // el catálogo todavía está vacío
        if (centers.length === 0 && !hasFilters) {
          return (
            <p className="font-body text-body-md text-light-on-surface-variant">
              Todavía no hay centros médicos disponibles.
            </p>
          )
        }

        // El texto libre; la localidad ya vino filtrada desde la API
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
            {(emergency24h || visible.some((center) => center.hasEmergency24h)) && (
              <div className="mb-gutter-md">
                <EmergencyNotice />
              </div>
            )}
            <CenterMapPanel centers={visible} open={mapOpen} onToggle={onToggleMap} />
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

function ProfessionalsResults({ localityId, specialtyId, coverageId, query, onReset }: ResultFilters) {
  const availability = useNextAvailability({ localityId, specialtyId, coverageId })
  const fetcher = useCallback(
    (signal: AbortSignal) => searchProfessionals({ localityId, specialtyId, coverageId }, signal),
    [localityId, specialtyId, coverageId],
  )
  const { state, retry } = useApiData(fetcher)
  return (
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {(profiles) => {
        const visible = profiles.filter(p => matchesName(p.name, query))
        if (!visible.length) return <EmptyResults title="No encontramos profesionales con esos filtros" onReset={onReset} />
        return (
          <>
            <p className="font-body text-body-md text-light-on-surface-variant mb-gutter-md">
              Mostrando{' '}
              <span className="tabular-nums font-semibold text-light-on-surface">{visible.length}</span>{' '}
              {visible.length === 1 ? 'profesional publicado' : 'profesionales publicados'}.
            </p>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg items-stretch">
              {visible.map((p) => {
                const coverages = p.coverages ?? []
                return (
                  <article
                    key={p.id}
                    className="h-full bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col justify-between gap-gutter-md"
                  >
                    <div className="flex flex-col gap-gutter-md">
                      <header className="flex items-start gap-gutter-md">
                        <ImageWithFallback
                          src=""
                          alt={p.name}
                          className="w-16 h-16 rounded-full object-cover border border-light-outline-variant shrink-0"
                          fallbackIcon="person"
                        />
                        <div className="flex-1 min-w-0">
                          <h2 className="font-headline text-title-lg text-light-primary truncate">
                            <Link className="hover:underline" to={`/profesionales/${p.id}`}>
                              {p.name}
                            </Link>
                          </h2>
                          <p className="font-body text-body-sm text-light-secondary font-semibold">
                            {p.specialty.name}
                          </p>
                          <p className="font-body text-body-sm text-light-on-surface-variant mt-0.5">
                            <Link className="hover:underline" to={`/centros/${p.establishment.id}`}>
                              {p.establishment.name}
                            </Link>{' '}
                            · {p.establishment.location.name}
                          </p>
                        </div>
                      </header>
                      <NextSlot state={availability} id={p.id} />

                      {(coverages.length > 0 || p.acceptsPrivateCare) && (
                        <div className="flex flex-wrap items-center gap-1.5">
                          <span className="font-label text-label-md text-light-on-surface-variant mr-0.5">
                            Coberturas:
                          </span>
                          {coverages.map((coverage) => (
                            <span
                              key={coverage.id}
                              className="px-2.5 py-0.5 rounded-full font-label text-label-md bg-soft-blue text-on-soft-blue"
                            >
                              {coverage.name}
                            </span>
                          ))}
                          {p.acceptsPrivateCare && (
                            <span className="px-2.5 py-0.5 rounded-full font-label text-label-md bg-soft-mint text-on-soft-mint">
                              Particular
                            </span>
                          )}
                        </div>
                      )}
                    </div>

                    <footer className="pt-gutter-md border-t border-light-surface-container grid grid-cols-1 sm:grid-cols-2 gap-gutter-sm">
                      <Link
                        to={`/profesionales/${p.id}`}
                        className="w-full inline-flex items-center justify-center px-4 py-2.5 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change whitespace-nowrap"
                      >
                        Ver perfil
                      </Link>
                      <Link
                        to={`/reservar?professionalId=${encodeURIComponent(p.id)}`}
                        className="w-full inline-flex items-center justify-center px-4 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change whitespace-nowrap"
                      >
                        Reservar turno
                      </Link>
                    </footer>
                  </article>
                )
              })}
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
        Probá otra localidad, especialidad o cobertura, o limpiá la búsqueda.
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
