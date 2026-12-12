import { Navigate, NavLink, Outlet } from 'react-router'
import { useSession } from '../identity/SessionContext'
import { adminSections } from './adminSections'

const sectionIcons: Record<string, string> = {
  catalogos: 'category',
  profesionales: 'medical_services',
}

export function AdminLayout() {
  const { user } = useSession()
  if (!user) return <Navigate to="/ingresar" replace />
  if (user.role !== 'Admin') {
    return (
      <main className="flex-1 w-full max-w-[1100px] mx-auto px-page-margin py-gutter-xl">
        <div role="alert" className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
          <span className="material-symbols-outlined text-[36px] text-light-error" aria-hidden="true">
            lock
          </span>
          <p className="font-body text-body-md text-light-on-surface-variant">Necesitás una cuenta de administración para ingresar.</p>
        </div>
      </main>
    )
  }

  return (
    <main className="flex-1 w-full max-w-[1100px] mx-auto px-page-margin py-gutter-xl space-y-gutter-lg">
      <header className="space-y-gutter-xs border-b border-light-outline-variant pb-gutter-md">
        <h1 className="font-headline text-headline-lg text-light-primary">Administración</h1>
        <p className="font-body text-body-md text-light-on-surface-variant">
          Gestioná catálogos del directorio, establecimientos y publicación de profesionales.
        </p>
      </header>
      <nav aria-label="Secciones de administración" className="flex flex-wrap gap-gutter-sm">
        {adminSections.map(({ path, label }) => (
          <NavLink key={path} to={'/admin/' + path}
            className={({ isActive }) => 'inline-flex items-center gap-2 rounded-md px-4 py-2 font-label text-label-lg transition-colors duration-state-change ' + (isActive
              ? 'bg-light-primary text-light-on-primary shadow-sm'
              : 'border border-light-outline-variant bg-light-surface-container-lowest text-light-primary hover:bg-soft-blue')}>
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              {sectionIcons[path] ?? 'tune'}
            </span>
            <span>{label}</span>
          </NavLink>
        ))}
      </nav>
      <Outlet />
    </main>
  )
}
