import { Navigate, NavLink, Outlet } from 'react-router'
import { useSession } from '../identity/SessionContext'
import { adminSections } from './adminSections'

export function AdminLayout() {
  const { user } = useSession()
  if (!user) return <Navigate to="/ingresar" replace />
  if (user.role !== 'Admin') {
    return <main className="flex-1 px-page-margin py-gutter-xl"><p role="alert">Necesitás una cuenta de administración para ingresar.</p></main>
  }

  return (
    <main className="flex-1 w-full max-w-[1100px] mx-auto px-page-margin py-gutter-xl space-y-gutter-lg">
      <h1 className="font-headline text-headline-md text-light-primary">Administración</h1>
      <nav aria-label="Secciones de administración" className="flex flex-wrap gap-gutter-sm">
        {adminSections.map(({ path, label }) => (
          <NavLink key={path} to={'/admin/' + path}
            className={({ isActive }) => 'rounded px-4 py-2 font-label text-label-lg ' + (isActive
              ? 'bg-light-primary text-light-on-primary' : 'border border-light-outline-variant hover:bg-soft-blue')}>
            {label}
          </NavLink>
        ))}
      </nav>
      <Outlet />
    </main>
  )
}
