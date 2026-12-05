import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { fetchProfessionalProfile } from '../api'
import type { PublicProfessionalProfile } from '../types'

export type ProfileStatus = 'loading' | 'not-found' | 'error'

const STATIC_DAYS = [
  { shortLabel: 'Lun 16', fullLabel: 'lunes 16 de diciembre', freeCount: 3 },
  { shortLabel: 'Mar 17', fullLabel: 'martes 17 de diciembre', freeCount: 2 },
  { shortLabel: 'Mié 18', fullLabel: 'miércoles 18 de diciembre', freeCount: 4 },
]

const STATIC_SLOTS = [
  { time: '09:00', available: false },
  { time: '09:30', available: true },
  { time: '10:00', available: true },
  { time: '10:30', available: true },
  { time: '11:00', available: false },
  { time: '11:30', available: true },
]

export function ProfileStatusMessage({ status }: { status: ProfileStatus }) {
  const message = {
    loading: 'Cargando ficha profesional…',
    'not-found': 'No encontramos este profesional. Es posible que ya no esté publicado.',
    error:
      'No pudimos cargar la ficha por un problema de conexión o del servidor. Intentá nuevamente más tarde.',
  }[status]

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <section className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg" aria-live="polite">
        <p role="status" className="font-body text-body-md text-light-on-surface-variant">
          {message}
        </p>
        {status === 'not-found' && (
          <Link to="/profesionales" className="mt-4 inline-block font-label text-label-lg text-light-secondary underline">
            Volver a profesionales
          </Link>
        )}
      </section>
    </main>
  )
}

export function ProfessionalProfileDetails({ profile }: { profile: PublicProfessionalProfile }) {
  const [selectedDayIndex, setSelectedDayIndex] = useState(0)
  const [selectedTime, setSelectedTime] = useState('10:30')
  const day = STATIC_DAYS[selectedDayIndex]

  return (
    <main className="flex-1 max-w-[1280px] w-full mx-auto px-page-margin py-gutter-xl">
      <nav
        aria-label="Ruta de navegación"
        className="flex items-center gap-2 font-body text-body-sm text-light-on-surface-variant mb-gutter-lg"
      >
        <Link to="/profesionales" className="hover:text-light-primary">
          Profesionales
        </Link>
        <span aria-hidden="true">/</span>
        <Link
          to={`/profesionales?esp=${encodeURIComponent(profile.specialty.name)}`}
          className="hover:text-light-primary"
        >
          {profile.specialty.name}
        </Link>
        <span aria-hidden="true">/</span>
        <span className="text-light-on-surface font-medium">{profile.name}</span>
      </nav>

      <div className="grid grid-cols-1 lg:grid-cols-12 gap-gutter-xl items-start">
        <div className="lg:col-span-7 flex flex-col gap-gutter-lg">
          <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col sm:flex-row gap-gutter-lg items-start">
            <span className="w-28 h-28 rounded-lg border border-light-outline-variant bg-soft-blue text-light-primary flex items-center justify-center shrink-0" aria-hidden="true">
              <span className="material-symbols-outlined text-[48px]">person</span>
            </span>
            <div className="flex-1 flex flex-col gap-gutter-sm">
              <div>
                <h1 className="font-headline text-headline-md text-light-primary">{profile.name}</h1>
                <p className="font-body text-body-md text-light-on-surface-variant mt-1">
                  Especialidad:{' '}
                  <span className="font-semibold text-light-secondary">{profile.specialty.name}</span>
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-gutter-md pt-2 text-body-sm text-light-on-surface-variant">
                <span className="inline-flex items-center gap-1.5">
                  <span className="material-symbols-outlined text-[18px] text-light-secondary" aria-hidden="true">mail</span>
                  <span>{profile.contact}</span>
                </span>
              </div>
            </div>
          </section>

          <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg flex flex-col gap-gutter-md">
            <h2 className="font-headline text-title-lg text-light-primary">Centro médico de atención</h2>
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-gutter-md p-gutter-md rounded bg-light-surface-container-low">
              <div className="flex items-start gap-gutter-md">
                <span className="w-10 h-10 rounded bg-soft-blue text-light-primary flex items-center justify-center shrink-0" aria-hidden="true">
                  <span className="material-symbols-outlined text-[20px]">local_hospital</span>
                </span>
                <div>
                  <h3 className="font-headline text-title-md text-light-primary">{profile.establishment.name}</h3>
                  <p className="font-body text-body-sm text-light-on-surface-variant">
                    {profile.establishment.address}, {profile.establishment.location.name}, {profile.establishment.province}
                  </p>
                  <p className="font-body text-body-sm text-light-on-surface-variant mt-0.5">
                    Contacto del establecimiento: {profile.establishment.contact}
                  </p>
                </div>
              </div>
              <Link
                to={`/centros/${profile.establishment.id}`}
                className="inline-flex items-center justify-center px-4 py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change shrink-0 whitespace-nowrap"
              >
                Ver centro
              </Link>
            </div>
          </section>

          <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg flex flex-col gap-gutter-md">
            <h2 className="font-headline text-title-lg text-light-primary">Coberturas</h2>
            <div className="flex flex-wrap gap-gutter-sm">
              {profile.coverages.map((coverage) => (
                <span key={coverage.id} className="px-3.5 py-2 rounded border border-light-outline-variant bg-light-surface-container-lowest font-label text-label-lg text-light-primary">
                  {coverage.name}
                </span>
              ))}
              {profile.acceptsPrivateCare && (
                <span className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded border border-light-primary/20 bg-soft-blue font-label text-label-lg text-on-soft-blue">
                  <span className="material-symbols-outlined text-[18px]" aria-hidden="true">payments</span>
                  Consulta particular
                </span>
              )}
              {profile.coverages.length === 0 && !profile.acceptsPrivateCare && (
                <p className="font-body text-body-sm text-light-on-surface-variant">No hay modalidades de atención informadas.</p>
              )}
            </div>
          </section>
        </div>

        <aside className="lg:col-span-5 bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col gap-gutter-md">
          <div className="flex items-center justify-between border-b border-light-surface-container pb-3">
            <div>
              <h2 className="font-headline text-title-lg text-light-primary">Disponibilidad de turnos</h2>
              <p className="font-body text-body-sm text-light-on-surface-variant">Vista de ejemplo · agenda próximamente</p>
            </div>
          </div>

          <div className="grid grid-cols-3 gap-gutter-sm">
            {STATIC_DAYS.map((staticDay, index) => {
              const isSelected = index === selectedDayIndex
              return (
                <button
                  key={staticDay.fullLabel}
                  type="button"
                  onClick={() => { setSelectedDayIndex(index); setSelectedTime('10:30') }}
                  aria-pressed={isSelected}
                  className={`p-2.5 rounded text-center cursor-pointer transition-colors duration-state-change ${isSelected ? 'border-2 border-light-secondary bg-soft-mint' : 'border border-light-outline-variant bg-light-surface-container-lowest hover:border-light-primary'}`}
                >
                  <span className={`block font-label text-label-md ${isSelected ? 'text-on-soft-mint' : 'text-light-on-surface'}`}>{staticDay.shortLabel}</span>
                  <span className={`block font-body text-body-sm tabular-nums ${isSelected ? 'text-light-secondary' : 'text-light-on-surface-variant'}`}>{staticDay.freeCount} libres</span>
                </button>
              )
            })}
          </div>

          <div className="flex flex-col gap-2">
            <span className="font-label text-label-md text-light-on-surface-variant">Horarios para el {day.fullLabel}:</span>
            <div className="grid grid-cols-3 gap-gutter-sm">
              {STATIC_SLOTS.map((slot) => {
                const isSelected = slot.available && selectedTime === slot.time
                return (
                  <button
                    key={slot.time}
                    type="button"
                    disabled={!slot.available}
                    onClick={() => setSelectedTime(slot.time)}
                    className={!slot.available
                      ? 'py-2 rounded bg-light-surface-container text-light-on-surface-variant font-mono text-mono-md line-through cursor-not-allowed tabular-nums'
                      : `py-2 rounded font-mono text-mono-md tabular-nums cursor-pointer transition-colors duration-state-change ${isSelected ? 'border-2 border-light-secondary bg-soft-mint text-on-soft-mint font-semibold' : 'border border-light-outline-variant bg-light-surface-container-lowest text-light-primary hover:border-light-secondary hover:bg-soft-mint'}`}
                  >
                    {slot.time}
                  </button>
                )
              })}
            </div>
            <div className="flex flex-wrap items-center gap-gutter-md pt-1 font-body text-body-sm text-light-on-surface-variant">
              <span className="inline-flex items-center gap-1.5"><span className="w-3 h-3 rounded border border-light-outline-variant bg-light-surface-container-lowest" />Disponible</span>
              <span className="inline-flex items-center gap-1.5"><span className="w-3 h-3 rounded border-2 border-light-secondary bg-soft-mint" />Seleccionado</span>
              <span className="inline-flex items-center gap-1.5"><span className="w-3 h-3 rounded bg-light-surface-container" />No disponible</span>
            </div>
          </div>

          <button
            type="button"
            disabled
            title="La reserva estará disponible próximamente"
            className="w-full inline-flex items-center justify-center gap-gutter-sm px-5 py-3 rounded bg-light-primary text-light-on-primary font-label text-label-lg opacity-50 cursor-not-allowed"
          >
            <span className="material-symbols-outlined text-[20px]" aria-hidden="true">calendar_add_on</span>
            <span>Reservar turno próximamente</span>
          </button>
        </aside>
      </div>
    </main>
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

    fetchProfessionalProfile(id, controller.signal).then(
      (result) => {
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
