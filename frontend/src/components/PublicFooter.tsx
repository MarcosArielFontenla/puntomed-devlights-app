import { Link } from 'react-router'

const FOOTER_LINKS = [
  { to: '/profesionales', label: 'Profesionales' },
  { to: '/centros', label: 'Centros médicos' },
  { to: '/mis-turnos', label: 'Mis turnos' },
  { to: '/ingresar', label: 'Acceso profesionales' },
]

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
          className="flex flex-wrap items-center gap-gutter-lg font-label text-label-md text-light-on-surface-variant"
        >
          {FOOTER_LINKS.map((link) => (
            <Link key={link.to} to={link.to} className="hover:text-light-primary whitespace-nowrap">
              {link.label}
            </Link>
          ))}
        </nav>
      </div>
    </footer>
  )
}