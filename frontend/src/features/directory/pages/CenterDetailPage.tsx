import illustration from '../components/centro.svg'
import { useCallback } from 'react'
import { Link, useParams } from 'react-router'
import { AsyncContent } from '../../../components/AsyncContent'
import { ImageWithFallback } from '../../../components/ImageWithFallback'
import { useApiData } from '../../../lib/useApiData'
import { usePageTitle } from '../../../lib/usePageTitle'
import { NextSlot, useNextAvailability } from '../components/NextSlot'
import { searchProfessionals } from '../../professionals/api'
import { getEstablishment } from '../api'
import { EmergencyBadge, EmergencyNotice } from '../components/EmergencyDeclaration'
import { formatLocation } from '../presentation'

const guidPattern = /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i

/**
 * Detalle público de un centro. Valida el id de la URL y delega en un componente
 * interno con `key={id}`: al cambiar de id se remonta y vuelve a "cargando".
 */
export function CenterDetailPage() {
  const { id } = useParams<{ id: string }>()

  if (!id || !guidPattern.test(id)) {
    return (
      <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
        <p className="font-body text-body-md">El centro solicitado no es válido.</p>
        <Link to="/centros" className="text-light-secondary hover:underline">
          Volver a centros médicos
        </Link>
      </main>
    )
  }

  return <CenterDetail key={id} id={id} />
}

function CenterDetail({ id }: { id: string }) {
  usePageTitle('Detalle del centro médico')

  // useCallback mantiene estable el fetcher mientras no cambie el id
  const fetcher = useCallback((signal: AbortSignal) => getEstablishment(id, signal), [id])
  const { state, retry } = useApiData(fetcher)

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <nav
        aria-label="Ruta de navegación"
        className="flex items-center gap-2 font-body text-body-sm text-light-on-surface-variant mb-gutter-lg"
      >
        <Link to="/centros" className="hover:text-light-primary">
          Centros médicos
        </Link>
        <span aria-hidden="true">/</span>
        <span className="text-light-on-surface font-medium">
          {state.status === 'success' && state.data ? state.data.name : 'Detalle'}
        </span>
      </nav>

      {/* La API devuelve null si no existe o está inactivo: se muestra como "vacío" */}
      <AsyncContent
        state={state}
        onRetry={retry}
        isEmpty={(center) => center === null}
        emptyMessage="No encontramos este centro o ya no está disponible."
      >
        {(center) =>
          center && (
            <>
              <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant overflow-hidden shadow-sm mb-gutter-xl grid grid-cols-1 lg:grid-cols-12">
                <div className="lg:col-span-5">
                  <ImageWithFallback
                    src={illustration}
                    alt={`Ilustración de centro médico en ${formatLocation(center)}`}
                    className="w-full h-64 lg:h-full bg-soft-blue object-contain"
                    fallbackIcon="local_hospital"
                    fallbackLabel={formatLocation(center)}
                  />
                </div>

                <div className="lg:col-span-7 min-w-0 [overflow-wrap:anywhere] p-gutter-md sm:p-gutter-xl flex flex-col gap-gutter-lg">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h1 className="font-headline text-headline-lg text-light-primary">
                      {center.name}
                    </h1>
                    {/* Solo se devuelven centros activos */}
                    <span className="px-3 py-1 rounded-full bg-soft-mint text-on-soft-mint font-label text-label-md">
                      Publicado
                    </span>
                  </div>

                  {center.hasEmergency24h && (
                    <div className="flex flex-col gap-2">
                      <EmergencyBadge />
                      <EmergencyNotice />
                    </div>
                  )}

                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-gutter-md [&>div:last-child]:sm:col-span-2 pt-gutter-md border-t border-light-surface-container">
                    <div>
                      <span className="block font-label text-label-md text-light-on-surface-variant">
                        Dirección
                      </span>
                      <span className="font-body text-body-md text-light-on-surface">
                        {center.address}, {formatLocation(center)}
                      </span>
                    </div>
                    <div>
                      <span className="block font-label text-label-md text-light-on-surface-variant">
                        Teléfono
                      </span>
                      <span className="font-body text-body-md text-light-on-surface tabular-nums">
                        {center.phone ? <a className="underline" href={`tel:${center.phone.replace(/[^+0-9]/g, '')}`}>{center.phone}</a> : 'No informado'}
                      </span>
                    </div>
                    <div>
                      <span className="block font-label text-label-md text-light-on-surface-variant">
                        Email
                      </span>
                      <span className="font-body text-body-md text-light-on-surface">
                        {center.email ? (
                          <a className="underline" href={`mailto:${center.email}`}>
                            {center.email.split(/(?=[@.])/).map((part, index) => (
                              <span key={index}><wbr />{part}</span>
                            ))}
                          </a>
                        ) : 'No informado'}
                      </span>
                    </div>
                  </div>
                </div>
              </section>

              <section className="flex flex-col gap-gutter-md">
                <h2 className="font-headline text-headline-md text-light-primary">
                  Profesionales que atienden en este centro
                </h2>
                <CenterProfessionals establishmentId={id} />
              </section>
            </>
          )
        }
      </AsyncContent>
    </main>
  )
}
function CenterProfessionals({ establishmentId }: { establishmentId: string }) {
  const availability = useNextAvailability({ establishmentId })
  const fetcher = useCallback((signal: AbortSignal) =>
    searchProfessionals({ establishmentId }, signal), [establishmentId])
  const { state, retry } = useApiData(fetcher)
  return (
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {items => {
        if (items.length === 0) {
          return (
            <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
              <span className="material-symbols-outlined text-[36px] text-light-on-surface-variant" aria-hidden="true">
                person_off
              </span>
              <p className="font-headline text-title-lg text-light-primary">
                Este centro todavía no tiene profesionales publicados
              </p>
              <p className="font-body text-body-md text-light-on-surface-variant">
                Podés explorar otros centros o buscar profesionales directamente en el directorio.
              </p>
            </div>
          )
        }

        return (
          <ul className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg items-stretch">
            {items.map(profile => {
              const coverages = profile.coverages ?? []
              return (
                <li
                  key={profile.id}
                  className="h-full bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col gap-gutter-md"
                >
                  <div className="flex flex-wrap items-start justify-between gap-gutter-md">
                    <div className="flex items-center gap-gutter-md min-w-0 flex-1">
                      <div className="w-12 h-12 rounded-full border border-light-outline-variant bg-soft-blue text-light-primary flex items-center justify-center shrink-0">
                        <span className="material-symbols-outlined text-[24px]" aria-hidden="true">
                          person
                        </span>
                      </div>
                      <div className="min-w-0">
                        <h3 className="font-headline text-title-lg text-light-primary truncate">
                          {profile.name}
                        </h3>
                        <p className="font-body text-body-sm text-light-secondary font-semibold">
                          {profile.specialty.name}
                        </p>
                      </div>
                    </div>

                    <Link
                      to={`/profesionales/${profile.id}`}
                      className="inline-flex items-center justify-center px-4 py-2 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change whitespace-nowrap shrink-0"
                    >
                      Ver perfil
                    </Link>
                  </div>

                  <NextSlot state={availability} id={profile.id} />
                  {(coverages.length > 0 || profile.acceptsPrivateCare) && (
                    <div className="pt-gutter-md border-t border-light-surface-container flex flex-wrap items-center gap-1.5">
                      <span className="font-label text-label-md text-light-on-surface-variant mr-0.5">
                        Coberturas:
                      </span>
                      {coverages.map(coverage => (
                        <span
                          key={coverage.id}
                          className="px-2.5 py-0.5 rounded-full font-label text-label-md bg-soft-blue text-on-soft-blue"
                        >
                          {coverage.name}
                        </span>
                      ))}
                      {profile.acceptsPrivateCare && (
                        <span className="px-2.5 py-0.5 rounded-full font-label text-label-md bg-soft-mint text-on-soft-mint">
                          Atención particular
                        </span>
                      )}
                    </div>
                  )}
                </li>
              )
            })}
          </ul>
        )
      }}
    </AsyncContent>
  )
}
