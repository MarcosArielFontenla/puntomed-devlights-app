import { Link } from 'react-router'

export function NotFound() {
  return (
    <section>
      <h1>Página no encontrada</h1>
      <Link to="/" className="mt-6 inline-block underline">Volver al inicio</Link>
    </section>
  )
}
