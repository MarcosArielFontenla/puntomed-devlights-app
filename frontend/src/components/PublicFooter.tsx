import { Link } from 'react-router'

export function PublicFooter() {
  return (
    <footer className="bg-light-surface-container-lowest border-t border-light-outline-variant">
      <div className="max-w-[1280px] mx-auto px-page-margin py-gutter-lg flex flex-col md:flex-row items-start md:items-center justify-between gap-gutter-md">
        <div className="flex flex-col gap-1">
          <span className="font-headline text-title-md text-light-primary">PuntoMed</span>
          <p className="font-body text-body-sm text-light-on-surface-variant">
            Proyecto académico con datos ficticios. Ante una urgencia médica, llamá al 107 (SAME).
          </p>
        </div>
        <nav
          aria-label="Enlaces del pie de página"
          className="flex flex-wrap items-center gap-gutter-md font-body text-body-sm text-light-on-surface-variant/80"
        >
          <Link
            to="/mi-perfil"
            className="hover:text-light-primary transition-colors duration-state-change whitespace-nowrap"
          >
            Acceso profesionales
          </Link>
          <span aria-hidden="true" className="text-light-outline-variant">
            ·
          </span>
          <Link
            to="/ingresar"
            className="hover:text-light-primary transition-colors duration-state-change whitespace-nowrap"
          >
            Acceso Administrador
          </Link>
        </nav>
      </div>
    </footer>
  )
}
