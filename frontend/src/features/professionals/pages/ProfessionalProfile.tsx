import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { getProfessionalProfile } from '../api'
import type { PublicProfessionalProfile } from '../types'

export type ProfileStatus = 'loading' | 'not-found' | 'error'

export function ProfileStatusMessage({ status }: { status: ProfileStatus }) {
  const message = {
    loading: 'Cargando ficha profesional…',
    'not-found': 'No encontramos este profesional. Es posible que ya no esté publicado.',
    error: 'No pudimos cargar la ficha por un problema de conexión o del servidor. Intentá nuevamente más tarde.',
  }[status]

  return (
    <section className="rounded-lg border border-slate-200 bg-white p-6" aria-live="polite">
      <p role="status" className="text-slate-700">{message}</p>
      {status === 'not-found' && <Link to="/" className="mt-4 inline-block text-teal-800 underline">Volver al inicio</Link>}
    </section>
  )
}

export function ProfessionalProfileDetails({ profile }: { profile: PublicProfessionalProfile }) {
  return (
    <article className="max-w-3xl rounded-xl border border-slate-200 bg-white p-6 shadow-sm sm:p-8">
      <p className="text-sm font-medium uppercase tracking-wide text-slate-500">Ficha pública profesional</p>
      <h1 className="mt-2 text-3xl font-semibold text-slate-900">{profile.fullName}</h1>
      <p className="mt-2 text-lg text-slate-700">{profile.specialty.name}</p>

      <div className="mt-8 grid gap-6 sm:grid-cols-2">
        <section>
          <h2 className="text-sm font-semibold uppercase tracking-wide text-slate-500">Lugar de atención</h2>
          <p className="mt-2 font-medium text-slate-900">{profile.establishment.name}</p>
          <p className="mt-1 text-slate-700">{profile.establishment.address}</p>
          <p className="mt-1 text-slate-700">{profile.establishment.location.name}, {profile.establishment.province}</p>
          <p className="mt-2 text-sm text-slate-600">Contacto del establecimiento: {profile.establishment.contact}</p>
        </section>

        <section>
          <h2 className="text-sm font-semibold uppercase tracking-wide text-slate-500">Contacto profesional</h2>
          <p className="mt-2 text-slate-900">{profile.contact}</p>
        </section>
      </div>

      <section className="mt-8 border-t border-slate-200 pt-6">
        <h2 className="text-sm font-semibold uppercase tracking-wide text-slate-500">Modalidades de atención</h2>
        {profile.acceptsPrivateCare && (
          <p className="mt-3 rounded-md bg-teal-50 px-4 py-3 font-medium text-teal-900">Ofrece atención particular.</p>
        )}
        {profile.coverages.length > 0 ? (
          <>
            <h3 className="mt-4 font-medium text-slate-900">Coberturas aceptadas</h3>
            <ul className="mt-2 flex flex-wrap gap-2">
              {profile.coverages.map(coverage => (
                <li key={coverage.id} className="rounded-full bg-slate-100 px-3 py-1 text-sm text-slate-700">{coverage.name}</li>
              ))}
            </ul>
          </>
        ) : (
          <p className="mt-3 text-slate-700">
            {profile.acceptsPrivateCare
              ? 'No declara coberturas aceptadas; ofrece atención particular.'
              : 'No hay coberturas aceptadas informadas.'}
          </p>
        )}
      </section>
    </article>
  )
}

export function ProfessionalProfile() {
  const { id = '' } = useParams()
  const [profile, setProfile] = useState<PublicProfessionalProfile | null>(null)
  const [status, setStatus] = useState<ProfileStatus>('loading')

  useEffect(() => {
    const controller = new AbortController()
    setProfile(null)
    setStatus('loading')

    getProfessionalProfile(id, controller.signal).then(
      (result: PublicProfessionalProfile | null) => {
        if (controller.signal.aborted) return

        if (!result) {
          setStatus('not-found')
          return
        }

        setProfile(result)
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        if (error instanceof DOMException && error.name === 'AbortError') return
        setStatus('error')
      },
    )

    return () => controller.abort()
  }, [id])

  if (profile) return <ProfessionalProfileDetails profile={profile} />
  return <ProfileStatusMessage status={status} />
}