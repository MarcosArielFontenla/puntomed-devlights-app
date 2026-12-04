import { Route, Routes } from 'react-router'
import { CenterDetailPage } from '../features/directory/pages/CenterDetailPage'
import { CentersPage } from '../features/directory/pages/CentersPage'
import { ProfessionalProfile } from '../features/professionals/pages/ProfessionalProfile'
import { ComingSoon } from '../pages/ComingSoon'
import { Home } from '../pages/Home'
import { NotFound } from '../pages/NotFound'
import { PublicLayout } from './PublicLayout'

export function App() {
  return (
    <Routes>
      <Route element={<PublicLayout />}>
        <Route path="/" element={<Home />} />

        {/*directorio público */}
        <Route path="/centros" element={<CentersPage />} />
        <Route path="/centros/:id" element={<CenterDetailPage />} />

        {/* Profesionales */}
        <Route path="/profesionales/:id" element={<ProfessionalProfile />} />

        {/* Pantallas de otras issues */}
        <Route path="/profesionales" element={<ComingSoon title="Buscar profesionales" />} />
        <Route path="/reservar" element={<ComingSoon title="Reservar turno" />} />
        <Route path="/mis-turnos" element={<ComingSoon title="Mis turnos" />} />
        <Route path="/ingresar" element={<ComingSoon title="Ingresar" />} />
        <Route path="/registro" element={<ComingSoon title="Crear cuenta" />} />

        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  )
}