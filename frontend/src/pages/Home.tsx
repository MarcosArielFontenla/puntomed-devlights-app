import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { AsyncContent } from '../components/AsyncContent'
import { getEstablishments, getLocalities, getSpecialties } from '../features/directory/api'
import { CenterCard } from '../features/directory/components/CenterCard'
import { specialtyIcon } from '../features/directory/presentation'
import { useApiData } from '../lib/useApiData'
import { usePageTitle } from '../lib/usePageTitle'

export function Home() {
  usePageTitle('Turnos médicos en Argentina')

  const navigate = useNavigate()
  const [searchMode, setSearchMode] = useState<'prof' | 'centros'>('prof')
  const [query, setQuery] = useState('')
  const [localityId, setLocalityId] = useState('')
  const [specialtyName, setSpecialtyName] = useState('')

  // Datos reales del backend (solo registros activos)
  const localities = useApiData(getLocalities)
  const specialties = useApiData(getSpecialties)
  const establishments = useApiData(getEstablishments)

  // Arma /profesionales?q=...&loc=...&esp=... o /centros?q=...&loc=...&esp=...
  const handleSubmit = (e: FormEvent) => {
    e.preventDefault()
    const params = new URLSearchParams()
    if (query.trim()) params.set('q', query.trim())
    if (localityId) params.set('loc', localityId)
    if (specialtyName) params.set('esp', specialtyName)
    const qs = params.toString()
    const base = searchMode === 'prof' ? '/profesionales' : '/centros'
    navigate(qs ? `${base}?${qs}` : base)
  }

  const tabClass = (active: boolean) =>
    `px-3.5 py-1.5 rounded-full font-label text-label-md transition-colors duration-state-change cursor-pointer whitespace-nowrap shrink-0 ${
      active
        ? 'bg-light-primary text-light-on-primary'
        : 'bg-light-surface-container-low text-light-on-surface-variant hover:text-light-primary'
    }`

  const inputClass =
    'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest py-2.5 text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-secondary focus:ring-2 focus:ring-soft-mint focus:outline-none'

  return (
    <main className="flex-1">
      {/* Hero y buscador */}
      <section className="bg-soft-blue border-b border-light-outline-variant">
        <div className="max-w-[1280px] mx-auto px-page-margin py-section">
          <div className="max-w-5xl mx-auto flex flex-col gap-gutter-lg">
            <div className="flex flex-col gap-gutter-sm text-center items-center">
              <h1 className="font-headline text-display-lg-mobile md:text-display-lg text-light-primary text-balance">
                Encontrá tu profesional de salud y reservá turno sin vueltas
              </h1>
              <p className="font-body text-body-lg text-light-on-surface-variant max-w-prose text-pretty">
                Consultá especialidades, centros médicos, coberturas aceptadas y horarios
                disponibles para consultas de 30 minutos.
              </p>
            </div>

            <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-md shadow-sm">
              <div
                className="flex items-center gap-gutter-sm border-b border-light-surface-container pb-3 mb-4"
                role="tablist"
                aria-label="Tipo de búsqueda"
              >
                <button
                  type="button"
                  role="tab"
                  aria-selected={searchMode === 'prof'}
                  onClick={() => setSearchMode('prof')}
                  className={tabClass(searchMode === 'prof')}
                >
                  Profesionales
                </button>
                <button
                  type="button"
                  role="tab"
                  aria-selected={searchMode === 'centros'}
                  onClick={() => setSearchMode('centros')}
                  className={tabClass(searchMode === 'centros')}
                >
                  Centros médicos
                </button>
              </div>

              <form
                onSubmit={handleSubmit}
                className="grid grid-cols-1 md:grid-cols-12 gap-gutter-sm items-end"
              >
                <div className="md:col-span-3">
                  <label className="flex flex-col gap-1">
                    <span className="font-label text-label-md text-light-on-surface">
                      {searchMode === 'prof' ? 'Nombre del profesional' : 'Nombre del centro'}
                    </span>
                    <div className="relative flex items-center">
                      <span
                        aria-hidden="true"
                        className="material-symbols-outlined text-light-on-surface-variant text-[20px] absolute left-3 pointer-events-none"
                      >
                        search
                      </span>
                      <input
                        type="text"
                        value={query}
                        onChange={(e) => setQuery(e.target.value)}
                        placeholder={
                          searchMode === 'prof'
                            ? 'Ej. Sofía'
                            : 'Ej. Clínica Demo...'
                        }
                        className={`${inputClass} pl-10 pr-3`}
                      />
                    </div>
                  </label>
                </div>

                <div className="md:col-span-3">
                  <label className="flex flex-col gap-1">
                    <span id="home-locality" className="font-label text-label-md text-light-on-surface">
                      Localidad
                    </span>
                    <div className="relative flex items-center">
                      <span
                        aria-hidden="true"
                        className="material-symbols-outlined text-light-on-surface-variant text-[20px] absolute left-3 pointer-events-none"
                      >
                        location_on
                      </span>
                      <select
                        aria-labelledby="home-locality"
                        value={localityId}
                        onChange={(e) => setLocalityId(e.target.value)}
                        className={`${inputClass} pl-10 pr-8`}
                      >
                        <option value="">Todas las localidades</option>
                        {localities.state.status === 'success' &&
                          localities.state.data.map((locality) => (
                            <option key={locality.id} value={String(locality.id)}>
                              {locality.name}, {locality.province}
                            </option>
                          ))}
                      </select>
                    </div>
                  </label>
                </div>

                <div className="md:col-span-4">
                  <label className="flex flex-col gap-1">
                    <span id="home-specialty" className="font-label text-label-md text-light-on-surface">
                      Especialidad
                    </span>
                    <div className="relative flex items-center">
                      <span
                        aria-hidden="true"
                        className="material-symbols-outlined text-light-on-surface-variant text-[20px] absolute left-3 pointer-events-none"
                      >
                        medical_services
                      </span>
                      <select
                        aria-labelledby="home-specialty"
                        value={specialtyName}
                        onChange={(e) => setSpecialtyName(e.target.value)}
                        className={`${inputClass} pl-10 pr-9`}
                      >
                        <option value="">Todas las especialidades</option>
                        {specialties.state.status === 'success' &&
                          specialties.state.data.map((specialty) => (
                            <option key={specialty.id} value={specialty.name}>
                              {specialty.name}
                            </option>
                          ))}
                      </select>
                    </div>
                  </label>
                </div>

                <div className="md:col-span-2">
                  <button
                    type="submit"
                    className="w-full px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer whitespace-nowrap"
                  >
                    {searchMode === 'prof' ? 'Buscar profesionales' : 'Buscar centros médicos'}
                  </button>
                </div>
              </form>
            </div>

            {/* Búsquedas frecuentes: las primeras especialidades del catálogo */}
            {specialties.state.status === 'success' && specialties.state.data.length > 0 && (
              <div className="flex flex-wrap items-center justify-center gap-gutter-sm">
                <span className="font-label text-label-md text-light-on-surface-variant">
                  Búsquedas frecuentes:
                </span>
                {specialties.state.data.slice(0, 4).map((item) => (
                  <Link
                    key={item.id}
                    to={`/profesionales?esp=${encodeURIComponent(item.name)}`}
                    className="px-3 py-1 rounded-full bg-light-surface-container-lowest border border-light-outline-variant text-body-sm text-light-primary hover:border-light-secondary hover:bg-soft-mint transition-colors duration-state-change whitespace-nowrap"
                  >
                    {item.name}
                  </Link>
                ))}
              </div>
            )}
          </div>
        </div>
      </section>

      {/* Especialidades */}
      <section className="max-w-[1280px] mx-auto px-page-margin py-section w-full">
        <div className="flex flex-col md:flex-row md:items-end justify-between gap-gutter-md mb-gutter-lg">
          <div>
            <h2 className="font-headline text-headline-md text-light-primary">
              Especialidades disponibles
            </h2>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Explorá profesionales publicados y verificá sus coberturas médicas.
            </p>
          </div>
          <Link
            to="/profesionales"
            className="inline-flex items-center gap-1 font-label text-label-lg text-light-secondary hover:underline self-start md:self-auto"
          >
            <span>Ver todos los profesionales</span>
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              arrow_forward
            </span>
          </Link>
        </div>

        <AsyncContent
          state={specialties.state}
          onRetry={specialties.retry}
          isEmpty={(items) => items.length === 0}
          emptyMessage="Todavía no hay especialidades disponibles."
        >
          {(items) => (
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-gutter-md items-stretch">
              {items.slice(0, 8).map((item) => (
                <Link
                  key={item.id}
                  to={`/profesionales?esp=${encodeURIComponent(item.name)}`}
                  className="h-full bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg hover:border-light-secondary hover:bg-soft-mint transition-colors duration-state-change flex flex-col justify-between gap-gutter-md"
                >
                  <div className="flex items-center justify-between w-full">
                    <span className="w-10 h-10 rounded-md bg-soft-blue text-light-primary flex items-center justify-center">
                      <span className="material-symbols-outlined text-[22px]" aria-hidden="true">
                        {specialtyIcon(item.name)}
                      </span>
                    </span>
                    <span
                      className="material-symbols-outlined text-light-secondary"
                      aria-hidden="true"
                    >
                      arrow_forward
                    </span>
                  </div>
                  <div>
                    <h3 className="font-headline text-title-lg text-light-primary">
                      {item.name}
                    </h3>
                    <p className="font-body text-body-sm text-light-on-surface-variant mt-1">
                      Ver profesionales
                    </p>
                  </div>
                </Link>
              ))}
            </div>
          )}
        </AsyncContent>
      </section>

      {/* Centros destacados: los dos primeros del catálogo */}
      <section className="bg-light-surface-container-low border-t border-light-outline-variant">
        <div className="max-w-[1280px] mx-auto px-page-margin py-section">
          <div className="flex flex-col md:flex-row md:items-end justify-between gap-gutter-md mb-gutter-lg">
            <div>
              <h2 className="font-headline text-headline-md text-light-primary">
                Centros médicos destacados
              </h2>
              <p className="font-body text-body-md text-light-on-surface-variant">
                Consultorios y centros ambulatorios con agenda online habilitada.
              </p>
            </div>
            <Link
              to="/centros"
              className="inline-flex items-center gap-1 font-label text-label-lg text-light-secondary hover:underline self-start md:self-auto"
            >
              <span>Explorar centros médicos</span>
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_forward
              </span>
            </Link>
          </div>

          <AsyncContent
            state={establishments.state}
            onRetry={establishments.retry}
            isEmpty={(items) => items.length === 0}
            emptyMessage="Todavía no hay centros médicos disponibles."
          >
            {(items) => (
              <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg items-stretch">
                {items.slice(0, 2).map((center) => (
                  <CenterCard key={center.id} center={center} />
                ))}
              </div>
            )}
          </AsyncContent>
        </div>
      </section>
    </main>
  )
}