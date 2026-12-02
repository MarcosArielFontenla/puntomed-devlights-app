import { Link, Route, Routes } from 'react-router'
import { Home } from '../pages/Home'
import { NotFound } from '../pages/NotFound'
import { ProfessionalProfile } from '../pages/ProfessionalProfile'

export function App() {
  return (
    <>
      <header className="border-b border-teal-900/15">
        <div className="container-width py-5">
          <Link to="/" className="brand">PuntoMed</Link>
        </div>
      </header>
      <main className="container-width py-12 sm:py-20">
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/profesionales/:id" element={<ProfessionalProfile />} />
          <Route path="*" element={<NotFound />} />
        </Routes>
      </main>
    </>
  )
}
