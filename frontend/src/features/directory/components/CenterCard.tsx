import illustration from './centro.svg'
import { Link } from 'react-router'
import { ImageWithFallback } from '../../../components/ImageWithFallback'
import { formatLocation } from '../presentation'
import { EmergencyBadge } from './EmergencyDeclaration'
import type { Establishment } from '../types'

/** Tarjeta de un centro médico (la usan el inicio y el listado). */
export function CenterCard({ center }: { center: Establishment }) {
  return (
    <article className="h-full bg-light-surface-container-lowest rounded-lg border border-light-outline-variant overflow-hidden shadow-sm flex flex-col">
      <ImageWithFallback
        src={illustration}
        alt={`Ilustración de centro médico en ${formatLocation(center)}`}
        className="w-full h-44 shrink-0 bg-soft-blue object-contain"
        fallbackIcon="local_hospital"
        fallbackLabel={formatLocation(center)}
      />

      <div className="p-gutter-lg flex-1 flex flex-col justify-between gap-gutter-md">
        <div className="flex flex-col gap-gutter-sm">
          <div className="flex items-start justify-between gap-2">
            <h2 className="font-headline text-title-lg text-light-primary">
              <Link to={`/centros/${center.id}`} className="hover:underline">
                {center.name}
              </Link>
            </h2>
            <span className="px-2 py-0.5 rounded-full bg-soft-mint text-on-soft-mint font-label text-label-md shrink-0">
              {center.province}
            </span>
          </div>

          <p className="font-body text-body-sm text-light-on-surface-variant flex items-center gap-1.5">
            <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
              location_on
            </span>
            <span>
              {center.address}, {center.localityName}
            </span>
          </p>

          <p className="font-body text-body-sm text-light-on-surface-variant flex items-center gap-1.5">
            <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
              call
            </span>
            <span className="tabular-nums">{center.phone}</span>
          </p>
        </div>

        <footer className="pt-gutter-md border-t border-light-surface-container flex flex-wrap items-center justify-between gap-gutter-sm">
          {center.hasEmergency24h && <EmergencyBadge />}
          <Link
            to={`/centros/${center.id}`}
            className="ml-auto inline-flex items-center justify-center px-4 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change whitespace-nowrap"
          >
            Ver centro
          </Link>
        </footer>
      </div>
    </article>
  )
}