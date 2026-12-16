import { Link } from 'react-router'
import { lazy, Suspense } from 'react'
import { getCenterMarkers } from '../presentation'
import type { Establishment } from '../types'

const CenterMap = lazy(() => import('./CenterMap').catch(() => ({
  default: () => <p role="status">No se pudo cargar el mapa. Podés consultar los centros en el listado.</p>,
})))

type Props = {
  centers: Establishment[]
  open: boolean
  onToggle: () => void
}

export function CenterMapPanel({ centers, open, onToggle }: Props) {
  const markers = getCenterMarkers(centers)

  const summary = <p className="mb-2 text-body-sm">{markers.length} de {centers.length} centros con ubicación en el mapa.</p>
  if (!open && markers.length === 0) return summary

  return (
    <section aria-label="Mapa de establecimientos" className="mb-gutter-lg">
      {summary}
      <button
        type="button"
        className="inline-flex items-center gap-2 rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue"
        aria-expanded={open}
        onClick={onToggle}
      >
        <span className="material-symbols-outlined text-[18px]" aria-hidden="true">map</span>
        {open ? 'Ocultar mapa' : 'Ver mapa'}
      </button>
      {open && (
        <div className="mt-3">
          {markers.length > 0 ? (
            <>
              <p className="mb-2 font-body text-body-sm text-light-on-surface-variant">
                Los marcadores usan coordenadas ficticias de demostración.
              </p>
              <Suspense fallback={<p role="status">Cargando mapa…</p>}>
                <CenterMap markers={markers} />
              </Suspense>
              <details className="mt-2 text-body-sm">
                <summary className="cursor-pointer">Identificar centros con marcadores cercanos o superpuestos</summary>
                <ul>
                  {markers.map(({ center }) => (
                    <li key={center.id}>
                      <Link className="underline" to={`/centros/${center.id}`}>{center.name} · {center.address}</Link>
                    </li>
                  ))}
                </ul>
              </details>
            </>
          ) : (
            <p role="status">No hay coordenadas para estos resultados. Podés consultar sus fichas en el listado.</p>
          )}
        </div>
      )}
    </section>
  )
}
