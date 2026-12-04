import { Link } from 'react-router'
import { usePageTitle } from '../lib/usePageTitle'

/** Marcador de lugar para pantallas que se construyen en otras issues. */
export function ComingSoon({ title }: { title: string }) {
  usePageTitle(title)

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-section flex flex-col items-center gap-3 text-center">
      <span
        className="material-symbols-outlined text-[40px] text-light-on-surface-variant"
        aria-hidden="true"
      >
        construction
      </span>
      <h1 className="font-headline text-headline-md text-light-primary">{title}</h1>
      <p className="font-body text-body-md text-light-on-surface-variant">
        Esta sección estará disponible próximamente.
      </p>
      <Link to="/centros" className="font-label text-label-lg text-light-secondary hover:underline">
        Ver centros médicos
      </Link>
    </main>
  )
}