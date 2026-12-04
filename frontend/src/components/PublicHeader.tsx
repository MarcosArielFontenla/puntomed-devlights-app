import { useState } from 'react'
import { Link, NavLink } from 'react-router'

// Opciones de navegación. `end` evita que "Inicio" figure activo en todas las rutas.
const NAV_ITEMS = [
  { to: '/', label: 'Inicio', end: true },
  { to: '/profesionales', label: 'Profesionales', end: false },
  { to: '/centros', label: 'Centros médicos', end: false },
  { to: '/reservar', label: 'Reservar turno', end: false },
]

// NavLink calcula solo si el enlace está activo (incluye /centros/5 para "Centros médicos")
const desktopLink = ({ isActive }: { isActive: boolean }) =>
  `font-label text-label-lg py-5 whitespace-nowrap shrink-0 border-b-2 transition-colors duration-state-change ${
    isActive
      ? 'text-light-secondary border-light-secondary'
      : 'text-light-on-surface-variant hover:text-light-primary border-transparent'
  }`

const mobileLink = ({ isActive }: { isActive: boolean }) =>
  `px-3 py-2.5 rounded font-label text-label-lg ${
    isActive ? 'bg-soft-mint text-on-soft-mint' : 'text-light-on-surface'
  }`

export function PublicHeader() {
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
  const closeMenu = () => setMobileMenuOpen(false)

  return (
    <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-outline-variant">
      <div className="max-w-[1280px] mx-auto px-page-margin h-16 flex items-center justify-between gap-gutter-lg">
        {/* Logo */}
        <Link to="/" onClick={closeMenu} className="flex items-center gap-gutter-sm shrink-0">
          <span className="w-9 h-9 rounded bg-light-primary flex items-center justify-center text-light-on-primary">
            <span className="material-symbols-outlined text-[20px]" aria-hidden="true">
              medical_services
            </span>
          </span>
          <span className="font-headline text-title-lg text-light-primary tracking-tight">
            PuntoMed
          </span>
        </Link>

        {/* Navegación de escritorio */}
        <nav aria-label="Navegación principal" className="hidden md:flex items-center gap-gutter-lg">
          {NAV_ITEMS.map((item) => (
            <NavLink key={item.to} to={item.to} end={item.end} className={desktopLink}>
              {item.label}
            </NavLink>
          ))}
        </nav>

        {/* Acceso (la autenticación se conecta en otra issue) */}
        <div className="flex items-center gap-gutter-sm shrink-0">
          <Link
            to="/ingresar"
            className="hidden sm:inline-flex px-4 py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change"
          >
            Ingresar
          </Link>
          <Link
            to="/registro"
            className="inline-flex px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change"
          >
            Crear cuenta
          </Link>

          <button
            type="button"
            onClick={() => setMobileMenuOpen((open) => !open)}
            aria-label={mobileMenuOpen ? 'Cerrar menú' : 'Abrir menú'}
            aria-expanded={mobileMenuOpen}
            className="md:hidden inline-flex items-center justify-center w-10 h-10 rounded border border-light-outline-variant text-light-primary hover:bg-soft-blue cursor-pointer"
          >
            <span className="material-symbols-outlined text-[22px]" aria-hidden="true">
              {mobileMenuOpen ? 'close' : 'menu'}
            </span>
          </button>
        </div>
      </div>

      {/* Menú móvil */}
      {mobileMenuOpen && (
        <nav
          aria-label="Navegación móvil"
          className="md:hidden border-t border-light-outline-variant bg-light-surface-container-lowest px-page-margin py-3 flex flex-col gap-1"
        >
          {NAV_ITEMS.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              onClick={closeMenu}
              className={mobileLink}
            >
              {item.label}
            </NavLink>
          ))}
          <NavLink to="/ingresar" onClick={closeMenu} className={mobileLink}>
            Ingresar
          </NavLink>
        </nav>
      )}
    </header>
  )
}