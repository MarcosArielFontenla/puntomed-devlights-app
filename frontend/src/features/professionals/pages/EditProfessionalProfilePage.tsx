import { useCallback, useEffect, useState } from 'react'
import { Link, Navigate } from 'react-router'
import { usePageTitle } from '../../../lib/usePageTitle'
import { getCoverages, getEstablishments, getSpecialties } from '../../directory/api'
import type { CatalogItem, Establishment } from '../../directory/types'
import { roleNavigation } from '../../identity/api'
import { useSession } from '../../identity/SessionContext'
import {
  fetchMyProfessionalProfile,
  ProfessionalApiError,
  updateMyProfessionalProfile,
} from '../api'
import { ProfessionalProfileEditor } from '../components/ProfessionalProfileEditor'
import type { MyProfessionalProfile, UpdateMyProfessionalProfileRequest } from '../types'

interface WorkspaceData {
  profile: MyProfessionalProfile
  specialties: CatalogItem[]
  establishments: Establishment[]
  coverages: CatalogItem[]
}

export function EditProfessionalProfilePage() {
  usePageTitle('Mi perfil profesional')
  const { session, user } = useSession()
  const [data, setData] = useState<WorkspaceData | null>(null)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState<ProfessionalApiError | null>(null)
  const [attempt, setAttempt] = useState(0)

  const isProfessional = user?.role === 'Professional'

  useEffect(() => {
    if (!isProfessional) {
      setLoading(false)
      return
    }

    const controller = new AbortController()
    setLoading(true)
    setLoadError(null)

    Promise.all([
      fetchMyProfessionalProfile(session, controller.signal),
      getSpecialties(controller.signal),
      getEstablishments(controller.signal),
      getCoverages(controller.signal),
    ]).then(
      ([profile, specialties, establishments, coverages]) => {
        if (controller.signal.aborted) return
        setData({ profile, specialties, establishments, coverages })
        setLoading(false)
      },
      (cause: unknown) => {
        if (controller.signal.aborted) return
        if (cause instanceof DOMException && cause.name === 'AbortError') return
        setLoadError(
          cause instanceof ProfessionalApiError
            ? cause
            : new ProfessionalApiError('No pudimos cargar tu perfil profesional. Intentá nuevamente.'),
        )
        setLoading(false)
      },
    )

    return () => controller.abort()
  }, [isProfessional, session, attempt])

  const handleSave = useCallback(
    async (payload: UpdateMyProfessionalProfileRequest) => {
      const updated = await updateMyProfessionalProfile(session, payload)
      setData((prev) => (prev ? { ...prev, profile: updated } : prev))
    },
    [session],
  )

  if (!user) {
    return <Navigate to="/ingresar" replace />
  }

  if (user.role !== 'Professional') {
    return (
      <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
        <section
          role="alert"
          className="rounded-lg border border-light-error bg-light-error-container text-light-on-error-container p-gutter-lg flex flex-col gap-3"
        >
          <h1 className="font-headline text-headline-md">Acceso exclusivo para profesionales</h1>
          <p className="font-body text-body-md">
            No tenés permiso para acceder a este recurso con tu cuenta actual.
          </p>
          <div>
            <Link
              to={roleNavigation[user.role].destination}
              className="inline-flex items-center px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container"
            >
              Volver al inicio
            </Link>
          </div>
        </section>
      </main>
    )
  }

  if (loading) {
    return (
      <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
        <section
          aria-busy="true"
          aria-label="Cargando perfil profesional"
          className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg"
        >
          <p role="status" className="font-body text-body-md text-light-on-surface-variant">
            Cargando tu espacio profesional…
          </p>
        </section>
      </main>
    )
  }

  if (loadError || !data) {
    return (
      <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
        <section
          role="alert"
          className="rounded-lg border border-light-error bg-light-error-container text-light-on-error-container p-gutter-lg flex flex-col gap-3"
        >
          <h1 className="font-headline text-headline-md">No pudimos abrir tu perfil</h1>
          <p className="font-body text-body-md">
            {loadError?.message ?? 'Ocurrió un error al cargar tu perfil profesional.'}
          </p>
          <div className="flex flex-wrap gap-3">
            {loadError?.status !== 403 && loadError?.status !== 404 && (
              <button
                type="button"
                onClick={() => setAttempt((n) => n + 1)}
                className="px-4 py-2 rounded bg-light-error text-light-on-error font-label text-label-lg cursor-pointer"
              >
                Reintentar
              </button>
            )}
            <Link
              to="/"
              className="px-4 py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-primary font-label text-label-lg"
            >
              Volver al inicio
            </Link>
          </div>
        </section>
      </main>
    )
  }

  const { profile, specialties, establishments, coverages } = data

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl flex flex-col gap-gutter-lg">
      {/* Encabezado del espacio profesional */}
      <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col gap-gutter-md">
        <div className="flex items-start sm:items-center gap-gutter-md min-w-0">
          <span
            className="w-16 h-16 rounded-full border border-light-outline-variant bg-soft-blue text-light-primary flex items-center justify-center shrink-0"
            aria-hidden="true"
          >
            <span className="material-symbols-outlined text-[32px]">person</span>
          </span>
          <div className="min-w-0 flex flex-col gap-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="font-label text-label-md text-light-secondary">
                Espacio profesional
              </span>
              <span aria-hidden="true" className="text-light-outline-variant">
                ·
              </span>
              {profile.isPublished ? (
                <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full bg-success-container text-on-success-container font-label text-label-md whitespace-nowrap">
                  <span className="material-symbols-outlined text-[15px]" aria-hidden="true">
                    verified
                  </span>
                  Publicado en el directorio
                </span>
              ) : (
                <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full bg-warning-container text-on-warning-container font-label text-label-md whitespace-nowrap">
                  <span className="material-symbols-outlined text-[15px]" aria-hidden="true">
                    hourglass_top
                  </span>
                  No publicado (gestionado por administración)
                </span>
              )}
            </div>
            <h1 className="font-headline text-headline-md text-light-primary truncate">
              {profile.name}
            </h1>
            <p className="font-body text-body-sm text-light-on-surface-variant">
              <span className="font-semibold text-light-secondary">{profile.specialty.name}</span> ·{' '}
              {profile.establishment.name} · {profile.establishment.location.name},{' '}
              {profile.establishment.province}
            </p>
          </div>
        </div>
      </section>

      {/* Navegación secundaria del espacio profesional */}
      <nav
        aria-label="Secciones del espacio profesional"
        className="border-b border-light-outline-variant flex items-center gap-gutter-md overflow-x-auto"
      >
        <span
          aria-current="page"
          className="inline-flex items-center gap-2 py-3 px-1 font-label text-label-lg border-b-2 border-light-secondary text-light-primary whitespace-nowrap shrink-0"
        >
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
            badge
          </span>
          <span>Mi Perfil</span>
        </span>
        <button
          type="button"
          disabled
          title="La configuración de horarios estará disponible próximamente"
          className="inline-flex items-center gap-2 py-3 px-1 font-label text-label-lg border-b-2 border-transparent text-light-on-surface-variant opacity-50 cursor-not-allowed whitespace-nowrap shrink-0"
        >
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
            schedule
          </span>
          <span>Disponibilidad (Horarios)</span>
        </button>
        <button
          type="button"
          disabled
          title="La agenda de turnos estará disponible próximamente"
          className="inline-flex items-center gap-2 py-3 px-1 font-label text-label-lg border-b-2 border-transparent text-light-on-surface-variant opacity-50 cursor-not-allowed whitespace-nowrap shrink-0"
        >
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
            calendar_month
          </span>
          <span>Mi Agenda</span>
        </button>
      </nav>

      <ProfessionalProfileEditor
        profile={profile}
        specialties={specialties}
        establishments={establishments}
        coverages={coverages}
        onSave={handleSave}
      />
    </main>
  )
}
