import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useSession } from '../../identity/SessionContext'
import type { AuthSession } from '../../identity/session'
import { scheduleZone } from '../../scheduling/schedule'
import { AgendaTotals } from '../components/AgendaTotals'
import { appointmentStatusLabel, type AppointmentStatus, type AttendanceStatus } from '../status'

type Entry = {
  id: string
  startsAtUtc: string
  status: AppointmentStatus
  patientName: string | null
  canRecordAttendance: boolean
}
const dayFormat = new Intl.DateTimeFormat('sv-SE', { timeZone: scheduleZone, year: 'numeric', month: '2-digit', day: '2-digit' })
const time = new Intl.DateTimeFormat('es-AR', { timeZone: scheduleZone, hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const secondaryButton = 'inline-flex items-center justify-center gap-1.5 rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50'
const attendanceButton = 'rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-1.5 font-label text-label-md text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'

const statusBadgeStyles: Record<AppointmentStatus, string> = {
  Confirmed: 'bg-success-container text-on-success-container',
  Completed: 'bg-soft-blue text-on-soft-blue',
  Cancelled: 'bg-light-error-container text-light-on-error-container',
  NoShow: 'bg-warning-container text-on-warning-container',
}

export function ProfessionalAgendaPage() {
  const { session, user } = useSession()
  const [day, setDay] = useState(() => dayFormat.format(new Date()))
  const [version, setVersion] = useState(0)
  const refresh = () => setVersion(v => v + 1)
  return (
    <main className="flex-1 w-full mx-auto max-w-[1280px] px-page-margin py-gutter-xl flex flex-col gap-gutter-lg">
      {!user ? (
        <>
          <h1 className="font-headline text-headline-lg text-light-primary">Mi agenda</h1>
          <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-md shadow-sm">
            <span className="material-symbols-outlined text-[36px] text-light-secondary" aria-hidden="true">
              calendar_month
            </span>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Necesitás iniciar sesión con tu cuenta profesional para ver los turnos del día.
            </p>
            <Link
              to="/ingresar"
              className="inline-flex items-center justify-center rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container transition-colors duration-state-change"
            >
              Ingresá para consultar tu agenda
            </Link>
          </div>
        </>
      ) : user.role !== 'Professional' ? (
        <>
          <h1 className="font-headline text-headline-lg text-light-primary">Mi agenda</h1>
          <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
            <span className="material-symbols-outlined text-[36px] text-light-on-surface-variant" aria-hidden="true">
              info
            </span>
            <p className="font-body text-body-md text-light-on-surface-variant">Esta sección es para profesionales.</p>
          </div>
        </>
      ) : (
        <>
          <header>
            <h1 className="font-headline text-headline-lg text-light-primary">Mi agenda</h1>
          </header>

          <section className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col lg:flex-row lg:items-end justify-between gap-gutter-md">
            <div className="flex flex-wrap items-end gap-gutter-md">
              <label className="flex flex-col gap-1.5 font-label text-label-lg text-light-primary">
                <span>Fecha en Argentina</span>
                <input
                  className="rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 font-body text-body-md text-light-on-surface focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none"
                  type="date"
                  value={day}
                  onChange={e => setDay(e.target.value)}
                />
              </label>
              <button type="button" className={secondaryButton} onClick={refresh}>
                <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                  refresh
                </span>
                <span>Actualizar</span>
              </button>
            </div>

            {/* Totales de la agenda propia del día elegido, junto al selector de fecha */}
            {day && <AgendaTotals key={[user.userId, day, version].join('/')} session={session} day={day} />}
          </section>

          {day ? (
            <AgendaDay key={[user.userId, day, version].join('/')} session={session} day={day} onSaved={refresh} />
          ) : (
            <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
              <span className="material-symbols-outlined text-[32px] text-light-on-surface-variant" aria-hidden="true">
                event
              </span>
              <p className="font-body text-body-md text-light-on-surface-variant">Elegí una fecha.</p>
            </div>
          )}
        </>
      )}
    </main>
  )
}

function AgendaDay({ session, day, onSaved }: { session: AuthSession; day: string; onSaved: () => void }) {
  const [entries, setEntries] = useState<Entry[] | null>(null)
  const [error, setError] = useState('')
  const [savingId, setSavingId] = useState<string | null>(null)
  const [attendanceError, setAttendanceError] = useState('')
  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      const response = await session.authorizedFetch('/api/appointments/me/agenda?date=' + encodeURIComponent(day), {}, controller.signal)
      if (!response.ok) throw new Error(response.status === 404
        ? 'Tu cuenta todavía no tiene un perfil profesional vinculado.' : 'No pudimos cargar la agenda.')
      const rows: Entry[] = await response.json()
      if (!controller.signal.aborted) setEntries(rows)
    }
    load().catch((e: unknown) => {
      if (!controller.signal.aborted) setError(e instanceof Error ? e.message : 'No pudimos cargar la agenda.')
    })
    return () => controller.abort()
  }, [session, day])

  async function recordAttendance(id: string, status: AttendanceStatus) {
    setSavingId(id)
    setAttendanceError('')
    try {
      const response = await session.authorizedFetch(`/api/appointments/me/agenda/${encodeURIComponent(id)}/attendance`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ status }),
      })
      if (response.ok) onSaved()
      else if (response.status === 409) {
        setAttendanceError('El turno cambió o todavía no terminó. Actualizá la agenda y revisá su estado.')
      } else {
        throw new Error()
      }
    } catch {
      setAttendanceError('No pudimos confirmar el cambio. Actualizá la agenda y volvé a intentar.')
    } finally {
      setSavingId(null)
    }
  }

  if (error) {
    return (
      <div
        role="alert"
        className="bg-light-error-container/50 rounded-lg border border-light-error/30 p-gutter-lg flex items-center gap-gutter-md text-light-on-error-container"
      >
        <span className="material-symbols-outlined text-[24px] shrink-0" aria-hidden="true">
          error
        </span>
        <p className="font-body text-body-md">{error}</p>
      </div>
    )
  }
  if (!entries) {
    return (
      <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
        <span className="material-symbols-outlined text-[32px] text-light-secondary" aria-hidden="true">
          hourglass_top
        </span>
        <p className="font-body text-body-md text-light-on-surface-variant">Cargando agenda…</p>
      </div>
    )
  }
  if (!entries.length) {
    return (
      <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
        <span className="material-symbols-outlined text-[36px] text-light-on-surface-variant" aria-hidden="true">
          event_busy
        </span>
        <p className="font-headline text-title-lg text-light-primary">No tenés turnos para este día.</p>
        <p className="font-body text-body-md text-light-on-surface-variant">
          Probá seleccionando otra fecha para consultar tus próximas reservas.
        </p>
      </div>
    )
  }
  return (
    <div className="flex flex-col gap-gutter-md">
      {attendanceError && (
        <div
          role="alert"
          className="bg-light-error-container/50 rounded-lg border border-light-error/30 p-gutter-md flex items-center gap-gutter-sm text-light-on-error-container"
        >
          <span className="material-symbols-outlined text-[20px] shrink-0" aria-hidden="true">
            error
          </span>
          <p className="font-body text-body-md">{attendanceError}</p>
        </div>
      )}
      <ol className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg">
        {entries.map(row => (
          <li
            key={row.id}
            className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col justify-between gap-gutter-md"
            aria-busy={savingId === row.id}
          >
            <div className="flex items-start justify-between gap-gutter-sm">
              <div className="flex items-center gap-gutter-md min-w-0">
                <div className="w-11 h-11 rounded-full bg-soft-blue text-light-primary flex items-center justify-center shrink-0">
                  <span className="material-symbols-outlined text-[22px]" aria-hidden="true">
                    person
                  </span>
                </div>
                <p className="font-headline text-title-lg text-light-primary truncate">
                  {row.patientName ?? 'Paciente'}
                  <span className="sr-only"> · </span>
                </p>
              </div>
              <span className={`px-2.5 py-0.5 rounded-full font-label text-label-md shrink-0 ${statusBadgeStyles[row.status]}`}>
                {appointmentStatusLabel[row.status]}
              </span>
            </div>

            <div className="bg-light-surface-container-low rounded-md px-gutter-md py-gutter-sm flex flex-col gap-1">
              <div className="flex items-center gap-1.5 text-light-primary">
                <span className="material-symbols-outlined text-[18px] text-light-secondary shrink-0" aria-hidden="true">
                  schedule
                </span>
                <time className="font-headline text-title-md tabular-nums" dateTime={row.startsAtUtc}>
                  {time.format(new Date(row.startsAtUtc))}
                </time>
              </div>
              <p className="font-mono text-body-sm text-light-on-surface-variant break-all">
                Código de reserva: {row.id}
              </p>
            </div>

            {row.canRecordAttendance && row.status === 'Confirmed' && (
              <div className="pt-gutter-sm border-t border-light-surface-container flex flex-wrap gap-gutter-sm">
                <button
                  type="button"
                  className={attendanceButton}
                  disabled={savingId !== null}
                  onClick={() => void recordAttendance(row.id, 'Completed')}
                >
                  Marcar como atendido
                </button>
                <button
                  type="button"
                  className={attendanceButton}
                  disabled={savingId !== null}
                  onClick={() => void recordAttendance(row.id, 'NoShow')}
                >
                  Marcar como ausente
                </button>
              </div>
            )}
          </li>
        ))}
      </ol>
    </div>
  )
}
