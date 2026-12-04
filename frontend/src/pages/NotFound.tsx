import { Link } from 'react-router'
import { usePageTitle } from '../lib/usePageTitle'

export function NotFound() {
  usePageTitle('Página no encontrada')

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-section flex flex-col items-center gap-3 text-center">
      <h1 className="font-headline text-headline-md text-light-primary">Página no encontrada</h1>
      <Link to="/" className="font-label text-label-lg text-light-secondary hover:underline">
        Volver al inicio
      </Link>
    </main>
  )
}