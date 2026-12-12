import { useCallback } from 'react'
import { Link, useParams } from 'react-router'
import { AsyncContent } from '../../../components/AsyncContent'
import { ImageWithFallback } from '../../../components/ImageWithFallback'
import { useApiData } from '../../../lib/useApiData'
import { usePageTitle } from '../../../lib/usePageTitle'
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
                    src=""
                    alt={`Imagen de ${center.name}`}
                    className="w-full h-full min-h-[260px] object-cover"
                    fallbackIcon="local_hospital"
                    fallbackLabel={formatLocation(center)}
                  />
                </div>

                <div className="lg:col-span-7 p-gutter-xl flex flex-col gap-gutter-lg">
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

                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-gutter-md pt-gutter-md border-t border-light-surface-container">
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
                        {center.phone}
                      </span>
                    </div>
                    <div>
                      <span className="block font-label text-label-md text-light-on-surface-variant">
                        Email
                      </span>
                      <span className="font-body text-body-md text-light-on-surface break-all">
                        {center.email ?? 'No informado'}
                      </span>
                    </div>
                  </div>
                </div>
              </section>

              <section className="flex flex-col gap-gutter-sm">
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
  const fetcher = useCallback((signal: AbortSignal) =>
    searchProfessionals({ establishmentId }, signal), [establishmentId])
  const { state, retry } = useApiData(fetcher)
  return <AsyncContent state={state} onRetry={retry} isEmpty={items => items.length === 0}
    emptyMessage="Este centro todavía no tiene profesionales publicados">
    {items => <ul className="grid gap-gutter-md md:grid-cols-2">
      {items.map(profile => <li key={profile.id} className="rounded-lg border p-gutter-md">
        <h3 className="font-headline text-title-md">{profile.name}</h3>
        <p>{profile.specialty.name}</p>
        <p>{[...profile.coverages.map(c => c.name), ...(profile.acceptsPrivateCare ? ['Atención particular'] : [])].join(' · ')}</p>
        <Link className="text-light-secondary underline" to={`/profesionales/${profile.id}`}>Ver perfil</Link>
      </li>)}
    </ul>}
  </AsyncContent>
}
