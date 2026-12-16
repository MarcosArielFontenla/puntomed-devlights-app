import { useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useSession } from '../../identity/SessionContext'
import { fetchProfessionalAvailability, fetchProfessionalProfile } from '../api'
import type { AvailableDay, AvailableSlot, PublicAvailability, PublicProfessionalProfile } from '../types'

export type ProfileStatus = 'loading' | 'not-found' | 'error'

export type AvailabilityState =
  | { status: 'loading' }
  | { status: 'error' }
  | { status: 'ready'; availability: PublicAvailability }

const ARGENTINA_TIME_ZONE = 'America/Argentina/Buenos_Aires'

const shortDayFormatter = new Intl.DateTimeFormat('es-AR', {
  weekday: 'short',
  day: 'numeric',
  timeZone: ARGENTINA_TIME_ZONE,
})

const fullDayFormatter = new Intl.DateTimeFormat('es-AR', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  timeZone: ARGENTINA_TIME_ZONE,
})

function parseCalendarDate(dateStr: string): Date {
  const [year, month, day] = dateStr.split('-').map(Number)
  return new Date(Date.UTC(year, (month || 1) - 1, day || 1, 12, 0, 0))
}

function formatShortDay(dateStr: string): string {
  const formatted = shortDayFormatter.format(parseCalendarDate(dateStr)).replace('.', '')
  return formatted.charAt(0).toUpperCase() + formatted.slice(1)
}

function formatFullDay(dateStr: string): string {
  return fullDayFormatter.format(parseCalendarDate(dateStr))
}

export function buildBookingPath(professionalId: string, slot: AvailableSlot): string {
  const params = new URLSearchParams({
    professionalId,
    startsAt: slot.startsAtUtc,
    endsAt: slot.endsAtUtc,
  })
  return `/reservar?${params.toString()}`
}

export function buildLoginRedirectPath(returnTo: string): string {
  const params = new URLSearchParams({ returnTo })
  return `/ingresar?${params.toString()}`
}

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

export function ProfessionalProfileDetails({
  profile,
  availabilityState = { status: 'loading' },
}: {
  profile: PublicProfessionalProfile
  availabilityState?: AvailabilityState
}) {
  const navigate = useNavigate()
  const { user } = useSession()
  const days: AvailableDay[] =
    availabilityState.status === 'ready' ? availabilityState.availability.days : []

  const [selectedDate, setSelectedDate] = useState('')
  const [selectedSlotStartUtc, setSelectedSlotStartUtc] = useState('')

  const activeDay = days.find((d) => d.date === selectedDate) ?? null
  const activeSlots = activeDay?.slots ?? []
  const activeSlot =
    activeSlots.find((s) => s.startsAtUtc === selectedSlotStartUtc) ?? null

  const handleSelectDay = (day: AvailableDay) => {
    setSelectedDate(day.date)
    setSelectedSlotStartUtc('')
  }

  const handleReserve = () => {
    if (!activeDay || !activeSlot) return
    const bookingPath = buildBookingPath(profile.id, activeSlot)
    if (!user) {
      navigate(buildLoginRedirectPath(bookingPath), {
        state: { returnTo: bookingPath },
      })
      return
    }
    navigate(bookingPath, {
      state: {
        professionalId: profile.id,
        professionalName: profile.name,
        date: activeDay.date,
        startsAtUtc: activeSlot.startsAtUtc,
        endsAtUtc: activeSlot.endsAtUtc,
        localStartTime: activeSlot.localStartTime,
        localEndTime: activeSlot.localEndTime,
      },
    })
  }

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
                {profile.registrationNumber && profile.jurisdiction && (
                  <p className="text-body-sm [overflow-wrap:anywhere]">Matrícula {profile.registrationNumber} · {profile.jurisdiction}</p>
                )}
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
              <p className="font-body text-body-sm text-light-on-surface-variant">
                Turnos de 30 minutos · horario argentino (UTC-3)
              </p>
            </div>
          </div>

          {availabilityState.status === 'loading' && (
            <div aria-live="polite" className="py-4">
              <p role="status" className="font-body text-body-sm text-light-on-surface-variant">
                Consultando horarios disponibles…
              </p>
            </div>
          )}

          {availabilityState.status === 'error' && (
            <div aria-live="polite" className="rounded border border-light-outline-variant bg-light-surface-container-low p-gutter-md">
              <p role="status" className="font-body text-body-sm text-light-on-surface-variant">
                No pudimos cargar los horarios disponibles en este momento. Intentá nuevamente más tarde.
              </p>
            </div>
          )}

          {availabilityState.status === 'ready' && days.length === 0 && (
            <div aria-live="polite" className="rounded border border-light-outline-variant bg-light-surface-container-low p-gutter-md">
              <p role="status" className="font-body text-body-sm text-light-on-surface-variant">
                Este profesional no tiene horarios disponibles en los próximos días.
              </p>
            </div>
          )}

          {availabilityState.status === 'ready' && days.length > 0 && (
            <>
              <div className="grid grid-cols-3 gap-gutter-sm">
                {days.map((day) => {
                  const isSelected = day.date === activeDay?.date
                  return (
                    <button
                      key={day.date}
                      type="button"
                      onClick={() => handleSelectDay(day)}
                      aria-pressed={isSelected}
                      className={`p-2.5 rounded text-center cursor-pointer transition-colors duration-state-change ${
                        isSelected
                          ? 'border-2 border-light-secondary bg-soft-mint'
                          : 'border border-light-outline-variant bg-light-surface-container-lowest hover:border-light-primary'
                      }`}
                    >
                      <span className={`block font-label text-label-md ${isSelected ? 'text-on-soft-mint' : 'text-light-on-surface'}`}>
                        {formatShortDay(day.date)}
                      </span>
                      <span className={`block font-body text-body-sm tabular-nums ${isSelected ? 'text-light-secondary' : 'text-light-on-surface-variant'}`}>
                        {day.slots.length} {day.slots.length === 1 ? 'libre' : 'libres'}
                      </span>
                    </button>
                  )
                })}
              </div>

              {activeDay ? (
                <div className="flex flex-col gap-2">
                  <span className="font-label text-label-md text-light-on-surface-variant">
                    Horarios para el {formatFullDay(activeDay.date)}:
                  </span>
                  <div className="grid grid-cols-3 gap-gutter-sm">
                    {activeSlots.map((slot) => {
                      const isSelected = activeSlot?.startsAtUtc === slot.startsAtUtc
                      return (
                        <button
                          key={slot.startsAtUtc}
                          type="button"
                          onClick={() => setSelectedSlotStartUtc(slot.startsAtUtc)}
                          aria-pressed={isSelected}
                          className={`py-2 rounded font-mono text-mono-md tabular-nums cursor-pointer transition-colors duration-state-change ${
                            isSelected
                              ? 'border-2 border-light-secondary bg-soft-mint text-on-soft-mint font-semibold'
                              : 'border border-light-outline-variant bg-light-surface-container-lowest text-light-primary hover:border-light-secondary hover:bg-soft-mint'
                          }`}
                        >
                          {slot.localStartTime}
                        </button>
                      )
                    })}
                  </div>
                  <div className="flex flex-wrap items-center gap-gutter-md pt-1 font-body text-body-sm text-light-on-surface-variant">
                    <span className="inline-flex items-center gap-1.5">
                      <span className="w-3 h-3 rounded border border-light-outline-variant bg-light-surface-container-lowest" />
                      Disponible
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <span className="w-3 h-3 rounded border-2 border-light-secondary bg-soft-mint" />
                      Seleccionado
                    </span>
                  </div>
                </div>
              ) : (
                <p className="font-body text-body-sm text-light-on-surface-variant">
                  Seleccioná un día para ver los horarios disponibles.
                </p>
              )}
            </>
          )}

          <button
            type="button"
            disabled={!activeSlot}
            onClick={handleReserve}
            className={`w-full inline-flex items-center justify-center gap-gutter-sm px-5 py-3 rounded bg-light-primary text-light-on-primary font-label text-label-lg transition-colors duration-state-change ${
              activeSlot ? 'hover:bg-light-primary-container cursor-pointer' : 'opacity-50 cursor-not-allowed'
            }`}
          >
            <span className="material-symbols-outlined text-[20px]" aria-hidden="true">calendar_add_on</span>
            <span>Reservar turno</span>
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
  const [availabilityState, setAvailabilityState] = useState<AvailabilityState>({ status: 'loading' })

  useEffect(() => {
    const controller = new AbortController()
    setProfile(null)
    setStatus('loading')
    setAvailabilityState({ status: 'loading' })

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

    fetchProfessionalAvailability(id, controller.signal).then(
      (availability) => {
        if (controller.signal.aborted) return
        setAvailabilityState({
          status: 'ready',
          availability: availability ?? {
            professionalId: id,
            timeZone: ARGENTINA_TIME_ZONE,
            days: [],
          },
        })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        if (error instanceof DOMException && error.name === 'AbortError') return
        setAvailabilityState({ status: 'error' })
      },
    )

    return () => controller.abort()
  }, [id])

  if (profile) {
    return <ProfessionalProfileDetails profile={profile} availabilityState={availabilityState} />
  }
  return <ProfileStatusMessage status={status} />
}
