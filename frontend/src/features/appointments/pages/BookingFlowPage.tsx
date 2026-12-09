import { useEffect, useMemo, useState } from 'react'
import { Link, Navigate, useLocation, useSearchParams } from 'react-router'
import { usePageTitle } from '../../../lib/usePageTitle'
import { roleNavigation } from '../../identity/api'
import { useSession } from '../../identity/SessionContext'
import type { AuthSession } from '../../identity/session'
import { fetchProfessionalAvailability, fetchProfessionalProfile } from '../../professionals/api'
import { buildLoginRedirectPath } from '../../professionals/pages/ProfessionalProfile'
import type { AvailableDay, AvailableSlot, PublicAvailability, PublicProfessionalProfile } from '../../professionals/types'

const STEP_LABELS = ['Fecha', 'Horario', 'Revisar', 'Confirmación']
const ARGENTINA_TIME_ZONE = 'America/Argentina/Buenos_Aires'

const shortDayFormatter = new Intl.DateTimeFormat('es-AR', {
  weekday: 'long',
  day: '2-digit',
  month: '2-digit',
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
  const formatted = shortDayFormatter.format(parseCalendarDate(dateStr)).replace(/[.,]/g, '')
  return formatted.charAt(0).toUpperCase() + formatted.slice(1)
}

function formatFullDay(dateStr: string): string {
  return fullDayFormatter.format(parseCalendarDate(dateStr))
}

type BookingLoadState =
  | { status: 'loading' }
  | { status: 'missing-id' }
  | { status: 'not-found' }
  | { status: 'error' }
  | { status: 'ready'; profile: PublicProfessionalProfile; availability: PublicAvailability }

function BookingFlowShell({
  backTo = '/profesionales',
  children,
}: {
  backTo?: string
  children: React.ReactNode
}) {
  return (
    <div className="min-h-screen flex flex-col bg-light-surface">
      <header className="sticky top-0 z-30 bg-light-surface-container-lowest border-b border-light-outline-variant">
        <div className="max-w-[960px] mx-auto px-page-margin h-16 flex items-center justify-between gap-gutter-md">
          <Link
            to={backTo}
            className="inline-flex items-center gap-1.5 font-label text-label-lg text-light-on-surface-variant hover:text-light-primary whitespace-nowrap"
          >
            <span className="material-symbols-outlined text-[20px]" aria-hidden="true">
              arrow_back
            </span>
            <span>Volver</span>
          </Link>
          <div className="flex items-center gap-gutter-sm">
            <span className="w-7 h-7 rounded bg-light-primary flex items-center justify-center text-light-on-primary">
              <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
                medical_services
              </span>
            </span>
            <span className="font-headline text-title-md text-light-primary whitespace-nowrap">
              Reserva de turno
            </span>
          </div>
          <span className="w-16 hidden sm:block" aria-hidden="true" />
        </div>
      </header>
      {children}
    </div>
  )
}

export function BookingFlowContent({
  profile,
  availability,
  session,
  initialStartsAt = '',
}: {
  profile: PublicProfessionalProfile
  availability: PublicAvailability
  session: AuthSession
  initialStartsAt?: string
}) {
  const [days, setDays] = useState(availability.days)

  const initialMatch = useMemo(() => {
    if (!initialStartsAt) return null
    for (const day of days) {
      const slot = day.slots.find((s) => Date.parse(s.startsAtUtc) === Date.parse(initialStartsAt))
      if (slot) return { date: day.date, slot }
    }
    return null
  }, [days, initialStartsAt])

  const [selectedDate, setSelectedDate] = useState<string>(() => initialMatch?.date ?? days[0]?.date ?? '')
  const [selectedStartsAt, setSelectedStartsAt] = useState<string>(() => initialMatch?.slot.startsAtUtc ?? '')
  const [step, setStep] = useState<number>(() => (initialMatch ? 3 : 1))
  const [notice, setNotice] = useState(initialStartsAt && !initialMatch
    ? 'El horario que elegiste antes de ingresar ya no está disponible. Elegí otro para continuar.' : '')
  const [pending, setPending] = useState(false)
  const [confirmationId, setConfirmationId] = useState('')

  const activeDay: AvailableDay | null = days.find((d) => d.date === selectedDate) ?? days[0] ?? null
  const activeSlots: AvailableSlot[] = activeDay?.slots ?? []
  const activeSlot: AvailableSlot | null =
    activeSlots.find((s) => s.startsAtUtc === selectedStartsAt) ?? null

  const morningSlots = activeSlots.filter((s) => s.localStartTime < '13:00')
  const afternoonSlots = activeSlots.filter((s) => s.localStartTime >= '13:00')

  const handleSelectDate = (day: AvailableDay) => {
    setSelectedDate(day.date)
    const stillValid = day.slots.some((s) => s.startsAtUtc === selectedStartsAt)
    if (!stillValid) {
      setSelectedStartsAt('')
    }
  }

  async function confirmBooking() {
    if (!activeSlot || pending) return
    setPending(true)
    setNotice('')
    try {
      const response = await session.authorizedFetch('/api/appointments', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ professionalId: profile.id, startsAtUtc: activeSlot.startsAtUtc }),
      })
      if (response.status === 409) {
        setSelectedStartsAt('')
        setStep(1)
        setDays([])
        setNotice('El horario seleccionado ya no está disponible. Elegí otro para continuar.')
        try {
          const latest = await fetchProfessionalAvailability(profile.id)
          setDays(latest?.days ?? [])
        } catch {
          setNotice('El horario ya no está disponible y no pudimos actualizar la agenda. Volvé a la ficha para consultar los horarios.')
        }
        return
      }
      if (response.status === 403) {
        setNotice('Necesitás una cuenta con perfil de paciente para confirmar el turno.')
        return
      }
      if (response.status !== 201) throw new Error()
      const receipt = await response.json()
      if (typeof receipt?.id !== 'string' || !receipt.id) throw new Error()
      setConfirmationId(receipt.id)
      setStep(4)
    } catch {
      setNotice('No pudimos verificar la confirmación. Consultá la disponibilidad en la ficha antes de volver a intentar.')
    } finally {
      setPending(false)
    }
  }

  return (
    <main className="flex-1 max-w-[960px] w-full mx-auto px-page-margin py-gutter-xl flex flex-col gap-gutter-lg">
      {/* 4-Step Progress Stepper */}
      <nav
        aria-label="Pasos de la reserva"
        className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-md"
      >
        <ol className="grid grid-cols-4 gap-2 text-center">
          {STEP_LABELS.map((label, idx) => {
            const stepNum = idx + 1
            const isCurrent = step === stepNum
            const isCompleted = step > stepNum
            const isDisabled = pending || step === 4 || (stepNum === 2 && !activeDay) || (stepNum === 3 && !activeSlot) || stepNum === 4

            return (
              <li key={label}>
                <button
                  type="button"
                  disabled={isDisabled}
                  onClick={() => {
                    if (!isDisabled && stepNum <= 3) {
                      setStep(stepNum)
                    }
                  }}
                  className={`w-full flex flex-col items-center gap-1 p-1.5 rounded transition-colors ${
                    isDisabled
                      ? 'cursor-default'
                      : 'hover:bg-light-surface-container-low cursor-pointer'
                  }`}
                >
                  <span
                    className={`w-7 h-7 rounded-full font-label text-label-md flex items-center justify-center tabular-nums ${
                      isCurrent
                        ? 'bg-light-primary text-light-on-primary'
                        : isCompleted
                          ? 'bg-light-secondary text-light-on-secondary'
                          : 'bg-light-surface-container-high text-light-on-surface-variant'
                    }`}
                  >
                    {stepNum}
                  </span>
                  <span
                    className={`font-label text-label-md hidden sm:inline ${
                      isCurrent
                        ? 'text-light-primary font-bold'
                        : isCompleted
                          ? 'text-light-primary'
                          : 'text-light-on-surface-variant'
                    }`}
                  >
                    {label}
                  </span>
                </button>
              </li>
            )
          })}
        </ol>
      </nav>
      {notice && <p role="alert" className="rounded border border-light-outline-variant p-gutter-md">{notice}</p>}

      {/* Preselected Professional Summary Header */}
      {step < 4 && (
        <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-md flex flex-col sm:flex-row sm:items-center justify-between gap-gutter-md">
          <div className="flex items-center gap-gutter-md min-w-0">
            <span
              className="w-12 h-12 rounded-full border border-light-outline-variant bg-soft-blue text-light-primary flex items-center justify-center shrink-0"
              aria-hidden="true"
            >
              <span className="material-symbols-outlined text-[24px]">person</span>
            </span>
            <div className="min-w-0">
              <span className="block font-label text-label-md text-light-on-surface-variant">
                Profesional seleccionado
              </span>
              <p className="font-headline text-title-md text-light-primary truncate">
                {profile.name}
              </p>
              <p className="font-body text-body-sm text-light-on-surface-variant truncate">
                <span className="text-light-secondary font-semibold">{profile.specialty.name}</span> ·{' '}
                {profile.establishment.name}
              </p>
            </div>
          </div>
          <Link
            to="/profesionales"
            className="inline-flex items-center justify-center gap-1.5 px-4 py-2 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue transition-colors duration-state-change whitespace-nowrap self-start sm:self-center shrink-0"
          >
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              swap_horiz
            </span>
            <span>Cambiar de profesional</span>
          </Link>
        </div>
      )}

      {/* Step 1: Select Date */}
      {step === 1 && (
        <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl shadow-sm flex flex-col gap-gutter-lg">
          <div>
            <h1 className="font-headline text-headline-md text-light-primary">
              1. Elegí una fecha disponible
            </h1>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Días de atención de{' '}
              <span className="font-semibold text-light-on-surface">{profile.name}</span> en{' '}
              <span>{profile.establishment.name}</span>.
            </p>
          </div>

          {days.length === 0 ? (
            <div className="rounded border border-light-outline-variant bg-light-surface-container-low p-gutter-md">
              <p role="status" className="font-body text-body-md text-light-on-surface-variant">
                Este profesional no tiene horarios disponibles en los próximos días.
              </p>
            </div>
          ) : (
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-gutter-sm">
              {days.map((day) => {
                const isSelected = activeDay?.date === day.date
                return (
                  <button
                    key={day.date}
                    type="button"
                    onClick={() => handleSelectDate(day)}
                    aria-pressed={isSelected}
                    className={`p-4 rounded-lg text-left cursor-pointer transition-colors duration-state-change ${
                      isSelected
                        ? 'border-2 border-light-secondary bg-soft-mint'
                        : 'border border-light-outline-variant bg-light-surface-container-lowest hover:border-light-secondary'
                    }`}
                  >
                    <span
                      className={`block font-label text-label-md ${
                        isSelected ? 'text-on-soft-mint' : 'text-light-primary'
                      }`}
                    >
                      {formatShortDay(day.date)}
                    </span>
                    <span
                      className={`block font-body text-body-sm mt-1 tabular-nums ${
                        isSelected ? 'text-light-secondary' : 'text-light-on-surface-variant'
                      }`}
                    >
                      {day.slots.length} {day.slots.length === 1 ? 'turno libre' : 'turnos libres'}
                    </span>
                  </button>
                )
              })}
            </div>
          )}

          <div className="flex justify-end">
            <button
              type="button"
              disabled={!activeDay}
              onClick={() => setStep(2)}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container disabled:opacity-50 disabled:cursor-not-allowed cursor-pointer whitespace-nowrap"
            >
              <span>Continuar a horario</span>
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_forward
              </span>
            </button>
          </div>
        </section>
      )}

      {/* Step 2: Select Time Slot */}
      {step === 2 && activeDay && (
        <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl shadow-sm flex flex-col gap-gutter-lg">
          <div className="pb-gutter-md border-b border-light-surface-container">
            <h1 className="font-headline text-headline-md text-light-primary">
              2. Elegí un horario disponible
            </h1>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Horarios disponibles para el{' '}
              <span className="font-semibold text-light-primary">{formatFullDay(activeDay.date)}</span>{' '}
              (horario argentino, UTC-3).
            </p>
          </div>

          <div className="flex flex-col gap-gutter-md">
            {morningSlots.length > 0 && (
              <div>
                <h2 className="font-label text-label-md text-light-on-surface-variant mb-2">
                  Turno mañana
                </h2>
                <div className="grid grid-cols-3 sm:grid-cols-6 gap-gutter-sm">
                  {morningSlots.map((slot) => {
                    const isSelected = activeSlot?.startsAtUtc === slot.startsAtUtc
                    return (
                      <button
                        key={slot.startsAtUtc}
                        type="button"
                        onClick={() => setSelectedStartsAt(slot.startsAtUtc)}
                        aria-pressed={isSelected}
                        className={`py-2.5 rounded font-mono text-mono-md tabular-nums cursor-pointer transition-colors duration-state-change ${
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
              </div>
            )}

            {afternoonSlots.length > 0 && (
              <div>
                <h2 className="font-label text-label-md text-light-on-surface-variant mb-2">
                  Turno tarde
                </h2>
                <div className="grid grid-cols-3 sm:grid-cols-6 gap-gutter-sm">
                  {afternoonSlots.map((slot) => {
                    const isSelected = activeSlot?.startsAtUtc === slot.startsAtUtc
                    return (
                      <button
                        key={slot.startsAtUtc}
                        type="button"
                        onClick={() => setSelectedStartsAt(slot.startsAtUtc)}
                        aria-pressed={isSelected}
                        className={`py-2.5 rounded font-mono text-mono-md tabular-nums cursor-pointer transition-colors duration-state-change ${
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
              </div>
            )}

            <div className="flex flex-wrap items-center gap-gutter-lg pt-2 font-body text-body-sm text-light-on-surface-variant">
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

          <div className="flex items-center justify-between pt-gutter-md border-t border-light-surface-container">
            <button
              type="button"
              onClick={() => setStep(1)}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue cursor-pointer whitespace-nowrap"
            >
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_back
              </span>
              <span>Cambiar fecha</span>
            </button>
            <button
              type="button"
              disabled={!activeSlot}
              onClick={() => { setNotice(''); setStep(3) }}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container disabled:opacity-50 disabled:cursor-not-allowed cursor-pointer whitespace-nowrap"
            >
              <span>Revisar y confirmar</span>
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_forward
              </span>
            </button>
          </div>
        </section>
      )}

      {step === 3 && activeDay && activeSlot && (
        <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl shadow-sm flex flex-col gap-gutter-lg">
          <div>
            <h1 className="font-headline text-headline-md text-light-primary">
              3. Revisá los datos de tu turno
            </h1>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Verificá el lugar y el horario antes de confirmar la reserva.
            </p>
          </div>

          <div className="rounded-lg border border-light-outline-variant bg-light-surface-container-low p-gutter-lg grid grid-cols-1 sm:grid-cols-2 gap-gutter-md">
            <div>
              <span className="block font-label text-label-md text-light-on-surface-variant">Profesional</span>
              <p className="font-headline text-title-md text-light-primary">{profile.name}</p>
              <p className="font-body text-body-sm text-light-secondary">{profile.specialty.name}</p>
            </div>
            <div>
              <span className="block font-label text-label-md text-light-on-surface-variant">Centro de atención</span>
              <p className="font-headline text-title-md text-light-primary">{profile.establishment.name}</p>
              <p className="font-body text-body-sm text-light-on-surface-variant">{profile.establishment.address}</p>
            </div>
            <div>
              <span className="block font-label text-label-md text-light-on-surface-variant">Fecha</span>
              <p className="font-body text-body-md text-light-on-surface capitalize">
                {formatFullDay(activeDay.date)}
              </p>
            </div>
            <div>
              <span className="block font-label text-label-md text-light-on-surface-variant">Horario</span>
              <p className="font-mono text-mono-md text-light-primary tabular-nums">
                {activeSlot.localStartTime} – {activeSlot.localEndTime} hs (UTC-3)
              </p>
            </div>
          </div>

          <p className="font-body text-body-md text-light-on-surface-variant">
            Modalidades de atención del profesional: {[
              ...profile.coverages.map((coverage) => coverage.name),
              ...(profile.acceptsPrivateCare ? ['Consulta particular'] : []),
            ].join(', ') || 'Consultá con el establecimiento'}.
          </p>

          <div className="flex items-center justify-between pt-gutter-md border-t border-light-surface-container">
            <button
              type="button"
              disabled={pending}
              onClick={() => setStep(2)}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue cursor-pointer whitespace-nowrap"
            >
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_back
              </span>
              <span>Cambiar horario</span>
            </button>
            <button
              type="button"
              disabled={pending}
              onClick={confirmBooking}
              className="inline-flex items-center gap-1.5 px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container cursor-pointer whitespace-nowrap"
            >
              <span>{pending ? 'Confirmando…' : 'Confirmar turno'}</span>
              <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                arrow_forward
              </span>
            </button>
          </div>
        </section>
      )}

      {step === 4 && activeDay && activeSlot && (
        <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl shadow-sm flex flex-col items-center text-center gap-gutter-md">
          <span
            className="w-14 h-14 rounded-full bg-soft-mint text-light-secondary flex items-center justify-center"
            aria-hidden="true"
          >
            <span className="material-symbols-outlined text-[32px]">event_available</span>
          </span>
          <h1 className="font-headline text-headline-md text-light-primary">
            Turno confirmado
          </h1>
          <p className="font-body text-body-md text-light-on-surface-variant max-w-md">
            Reservaste el turno con <span className="font-semibold text-light-on-surface">{profile.name}</span> para el{' '}
            <span className="font-semibold text-light-on-surface">{formatFullDay(activeDay.date)}</span> a las{' '}
            <span className="font-mono font-semibold text-light-primary">{activeSlot.localStartTime} hs</span> (hora argentina).
          </p>
          <p>Código de reserva: {confirmationId}</p>
          <Link to="/mis-turnos" className="text-light-primary underline">Ver mis turnos</Link>
          <div className="flex flex-wrap justify-center gap-gutter-sm pt-2">
            <Link
              to={`/profesionales/${profile.id}`}
              className="px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container"
            >
              Volver a la ficha
            </Link>
          </div>
        </section>
      )}
    </main>
  )
}

export function BookingFlowPage() {
  usePageTitle('Reservar turno')
  const { user, session } = useSession()
  const location = useLocation()
  const [searchParams] = useSearchParams()
  const professionalId = searchParams.get('professionalId')?.trim() ?? ''
  const initialStartsAt = searchParams.get('startsAt')?.trim() ?? ''
  const [state, setState] = useState<BookingLoadState>(() =>
    professionalId ? { status: 'loading' } : { status: 'missing-id' },
  )

  useEffect(() => {
    if (!user || user.role !== 'Patient') return
    if (!professionalId) {
      setState({ status: 'missing-id' })
      return
    }

    const controller = new AbortController()
    setState({ status: 'loading' })

    Promise.all([
      fetchProfessionalProfile(professionalId, controller.signal),
      fetchProfessionalAvailability(professionalId, controller.signal),
    ]).then(
      ([profile, availability]) => {
        if (controller.signal.aborted) return
        if (!profile) {
          setState({ status: 'not-found' })
          return
        }
        setState({
          status: 'ready',
          profile,
          availability: availability ?? {
            professionalId,
            timeZone: ARGENTINA_TIME_ZONE,
            days: [],
          },
        })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        if (error instanceof DOMException && error.name === 'AbortError') return
        setState({ status: 'error' })
      },
    )

    return () => controller.abort()
  }, [professionalId, user])

  if (!user) {
    const returnTo = `${location.pathname}${location.search}`
    return <Navigate to={buildLoginRedirectPath(returnTo)} state={{ returnTo }} replace />
  }

  const backTo = professionalId
    ? `/profesionales/${encodeURIComponent(professionalId)}`
    : '/profesionales'

  if (user.role !== 'Patient') {
    return (
      <BookingFlowShell backTo={backTo}>
        <main className="flex-1 max-w-[960px] w-full mx-auto px-page-margin py-gutter-xl">
          <section className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg flex flex-col gap-3">
            <h1 className="font-headline text-headline-md text-light-primary">Acceso restringido</h1>
            <p role="status" className="font-body text-body-md text-light-on-surface-variant">
              No tenés permiso para reservar un turno con tu cuenta actual. Ingresá con una cuenta de paciente.
            </p>
            <div>
              <Link
                to={roleNavigation[user.role].destination}
                className="inline-flex items-center px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container"
              >
                Volver a mi espacio
              </Link>
            </div>
          </section>
        </main>
      </BookingFlowShell>
    )
  }

  if (state.status === 'missing-id' || state.status === 'not-found') {
    return (
      <BookingFlowShell>
        <main className="flex-1 max-w-[960px] w-full mx-auto px-page-margin py-gutter-xl">
          <section className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg flex flex-col gap-3">
            <h1 className="font-headline text-headline-md text-light-primary">
              {state.status === 'missing-id' ? 'Elegí un profesional para reservar' : 'Profesional no disponible'}
            </h1>
            <p role="status" className="font-body text-body-md text-light-on-surface-variant">
              {state.status === 'missing-id'
                ? 'Seleccioná un profesional y un horario desde el catálogo para continuar con la reserva.'
                : 'No encontramos este profesional o ya no se encuentra publicado.'}
            </p>
            <div>
              <Link
                to="/profesionales"
                className="inline-flex items-center px-4 py-2 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container"
              >
                Ir a profesionales
              </Link>
            </div>
          </section>
        </main>
      </BookingFlowShell>
    )
  }

  if (state.status === 'loading') {
    return (
      <BookingFlowShell>
        <main className="flex-1 max-w-[960px] w-full mx-auto px-page-margin py-gutter-xl">
          <section className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg" aria-live="polite">
            <p role="status" className="font-body text-body-md text-light-on-surface-variant">
              Cargando disponibilidad del profesional…
            </p>
          </section>
        </main>
      </BookingFlowShell>
    )
  }

  if (state.status === 'error') {
    return (
      <BookingFlowShell>
        <main className="flex-1 max-w-[960px] w-full mx-auto px-page-margin py-gutter-xl">
          <section role="alert" className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg flex flex-col gap-3">
            <p className="font-body text-body-md text-light-on-surface-variant">
              No pudimos cargar los datos para la reserva. Intentá nuevamente más tarde.
            </p>
            <div>
              <Link
                to={`/profesionales/${encodeURIComponent(professionalId)}`}
                className="inline-flex items-center px-4 py-2 rounded border border-light-outline-variant text-light-primary font-label text-label-lg hover:bg-soft-blue"
              >
                Volver a la ficha
              </Link>
            </div>
          </section>
        </main>
      </BookingFlowShell>
    )
  }

  return (
    <BookingFlowShell backTo={backTo}>
      <BookingFlowContent
        key={`${user.userId}:${professionalId}:${initialStartsAt}`}
        session={session}
        profile={state.profile}
        availability={state.availability}
        initialStartsAt={initialStartsAt}
      />
    </BookingFlowShell>
  )
}
