import { Navigate, Route, Routes } from 'react-router'
import { AdminLayout } from '../features/admin/AdminLayout'
import { adminSections } from '../features/admin/adminSections'
import { PatientAppointmentsPage } from '../features/appointments/pages/PatientAppointmentsPage'
import { BookingFlowPage } from '../features/appointments/pages/BookingFlowPage'
import { CenterDetailPage } from '../features/directory/pages/CenterDetailPage'
import { CentersPage } from '../features/directory/pages/CentersPage'
import { AuthPage } from '../features/identity/AuthPage'
import { SessionProvider } from '../features/identity/SessionProvider'
import { EditProfessionalProfilePage } from '../features/professionals/pages/EditProfessionalProfilePage'
import { ProfessionalProfile } from '../features/professionals/pages/ProfessionalProfile'
import { ProfessionalAgendaPage } from '../features/appointments/pages/ProfessionalAgendaPage'
import { WeeklySchedulePage } from '../features/scheduling/WeeklySchedulePage'
import { schedulePath } from '../features/scheduling/schedule'
import { ComingSoon } from '../pages/ComingSoon'
import { Home } from '../pages/Home'
import { NotFound } from '../pages/NotFound'
import { PublicLayout } from './PublicLayout'

export function App() {
  return (
    <SessionProvider>
      <Routes>
        <Route element={<PublicLayout />}>
          <Route path="/" element={<Home />} />
          <Route path="/admin" element={<AdminLayout />}>
            {adminSections.length > 0 && <Route index element={<Navigate to={adminSections[0].path} replace />} />}
            {adminSections.map(({ path, Page }) => <Route key={path} path={path} element={<Page />} />)}
          </Route>

          {/*directorio público */}
          <Route path="/centros" element={<CentersPage />} />
          <Route path="/centros/:id" element={<CenterDetailPage />} />

          <Route path="/profesionales/:id" element={<ProfessionalProfile />} />
          <Route path="/profesional/agenda" element={<ProfessionalAgendaPage />} />
          <Route path={schedulePath} element={<WeeklySchedulePage />} />
          <Route path="/mi-perfil" element={<EditProfessionalProfilePage />} />

          {/* Pantallas de otras issues */}
          <Route path="/profesionales" element={<ComingSoon title="Buscar profesionales" />} />
          <Route path="/mis-turnos" element={<PatientAppointmentsPage />} />
          <Route path="/ingresar" element={<AuthPage key="login" mode="login" />} />
          <Route path="/registro" element={<AuthPage key="register" mode="register" />} />

          <Route path="*" element={<NotFound />} />
        </Route>
        <Route path="/reservar" element={<BookingFlowPage />} />
      </Routes>
    </SessionProvider>
  )
}