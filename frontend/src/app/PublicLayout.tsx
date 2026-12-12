import { useEffect } from 'react'
import { Outlet, useLocation } from 'react-router'
import { PublicFooter } from '../components/PublicFooter'
import { PublicHeader } from '../components/PublicHeader'

/** Vuelve arriba al cambiar de pantalla */
function ScrollToTop() {
  const { pathname } = useLocation()

  useEffect(() => {
    window.scrollTo(0, 0)
  }, [pathname])

  return null
}

/** Estructura común: header arriba, la pantalla de la ruta (Outlet) y footer abajo. */
export function PublicLayout() {
  return (
    <div className="min-h-screen flex flex-col bg-light-surface text-light-on-surface font-body">
      <ScrollToTop />
      <PublicHeader />
      <div className="flex-1 flex flex-col">
        <Outlet />
      </div>
      <PublicFooter />
    </div>
  )
}