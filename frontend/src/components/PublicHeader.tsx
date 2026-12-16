import { useRef, useState } from 'react'
import { Link, NavLink, useLocation, useNavigate } from 'react-router'
import { roleNavigation } from '../features/identity/api'
import { useSession } from '../features/identity/SessionContext'
import { getSafeReturnTo } from '../features/identity/returnTo'
import { schedulePath } from '../features/scheduling/schedule'

// Opciones de navegación. `end` evita que "Inicio" figure activo en todas las rutas.
const NAV_ITEMS = [
  { to: '/', label: 'Inicio', end: true },
  { to: '/profesionales', label: 'Profesionales', end: false },
  { to: '/centros', label: 'Centros médicos', end: false },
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
  const homeLink = useRef<HTMLAnchorElement>(null)
  const menuToggle = useRef<HTMLButtonElement>(null)
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false)
  const closeMenu = () => setMobileMenuOpen(false)
  const { session, user } = useSession()
  const navigate = useNavigate()
  const location = useLocation()
  const returnTo = location.pathname === '/ingresar' || location.pathname === '/registro'
    ? getSafeReturnTo(location.state, location.search)
    : null
  const role = user && roleNavigation[user.role]
  const items = user?.role === 'Professional'
    ? [...NAV_ITEMS, { to: schedulePath, label: 'Mis horarios', end: true }, { to: '/profesional/agenda', label: 'Mi agenda', end: true }]
    : NAV_ITEMS
  const logout = (focusTarget: HTMLElement | null) => {
    session.logout(location.key)
    navigate('/', { replace: true })
    closeMenu()
    focusTarget?.focus()
  }

  const navigation = user?.role === 'Patient'
    ? [...items, { to: '/mis-turnos', label: 'Mis turnos', end: true }]
    : items

  return (
    <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-outline-variant">
      <div className="max-w-[1280px] mx-auto px-page-margin h-16 flex items-center justify-between gap-gutter-lg">
        {/* Logo */}
        <Link ref={homeLink} to="/" onClick={closeMenu} className="flex items-center gap-gutter-sm shrink-0">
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
        <nav aria-label="Navegación principal" className="hidden lg:flex items-center gap-gutter-lg">
          {navigation.map((item) => (
            <NavLink key={item.to} to={item.to} end={item.end} className={desktopLink}>
              {item.label}
            </NavLink>
          ))}
        </nav>

        {/* Acceso a la cuenta */}
        <div className="flex items-center gap-gutter-sm shrink-0">
          {role ? (
            <div className="hidden lg:flex items-center gap-3 font-label text-label-lg">
              {user.role === 'Patient' ? (
                <span className="px-2.5 py-1 rounded-full bg-soft-mint text-on-soft-mint">{role.label}</span>
              ) : (
                <Link className="text-light-secondary hover:underline" to={role.destination}>{role.label}</Link>
              )}
              <button type="button" onClick={() => logout(homeLink.current)} className="px-3 py-2 rounded border border-light-outline-variant text-light-primary hover:bg-soft-blue cursor-pointer">
                Cerrar sesión
              </button>
            </div>
          ) : (
            <>
              <Link
                to="/ingresar"
                className="hidden sm:inline-flex px-4 py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change"
              >
                Ingresar
              </Link>
              <Link
                to="/registro"
                state={returnTo ? { returnTo } : undefined}
                className="inline-flex px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container transition-colors duration-state-change"
              >
                Crear cuenta
              </Link>
            </>
          )}

          <button
            type="button"
            ref={menuToggle}
            onClick={() => setMobileMenuOpen((open) => !open)}
            aria-label={mobileMenuOpen ? 'Cerrar menú' : 'Abrir menú'}
            aria-expanded={mobileMenuOpen}
            className="lg:hidden inline-flex items-center justify-center w-10 h-10 rounded border border-light-outline-variant text-light-primary hover:bg-soft-blue cursor-pointer"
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
          className="lg:hidden border-t border-light-outline-variant bg-light-surface-container-lowest px-page-margin py-3 flex flex-col gap-1"
        >
          {navigation.map((item) => (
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
          {role ? (
            <>
              {user.role === 'Patient' ? (
                <span className="px-3 py-2.5 rounded font-label text-label-lg text-on-soft-mint bg-soft-mint self-start">{role.label}</span>
              ) : (
                <Link to={role.destination} onClick={closeMenu} className="px-3 py-2.5 rounded font-label text-label-lg text-light-secondary hover:bg-soft-blue">{role.label}</Link>
              )}
              <button type="button" onClick={() => logout(menuToggle.current)} className="px-3 py-2.5 rounded text-left font-label text-label-lg text-light-on-surface hover:bg-soft-blue">
                Cerrar sesión
              </button>
            </>
          ) : (
            <NavLink to="/ingresar" onClick={closeMenu} className={mobileLink}>Ingresar</NavLink>
          )}
        </nav>
      )}
    </header>
  )
}