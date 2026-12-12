import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useSession } from '../../identity/SessionContext'
import type { AuthSession } from '../../identity/session'
import { scheduleZone } from '../../scheduling/schedule'
import { appointmentStatusLabel, type AppointmentStatus } from '../status'

type Appointment = { id: string; startsAtUtc: string; status: AppointmentStatus; professionalName: string | null }
const date = new Intl.DateTimeFormat('es-AR', { dateStyle: 'long', timeStyle: 'short', hourCycle: 'h23', timeZone: scheduleZone })
const secondaryButton = 'inline-flex items-center justify-center gap-1.5 rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'
const primaryLink = 'inline-flex items-center justify-center gap-1.5 rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container transition-colors duration-state-change whitespace-nowrap'

const statusBadgeStyles: Record<AppointmentStatus, string> = {
  Confirmed: 'bg-success-container text-on-success-container',
  Completed: 'bg-soft-blue text-on-soft-blue',
  Cancelled: 'bg-light-error-container text-light-on-error-container',
  NoShow: 'bg-warning-container text-on-warning-container',
}

export function PatientAppointmentsPage() {
  const { session, user } = useSession()
  return (
    <main className="flex-1 w-full mx-auto max-w-[1280px] px-page-margin py-gutter-xl">
      {!user ? (
        <section className="flex flex-col gap-gutter-lg">
          <h1 className="font-headline text-headline-lg text-light-primary">Mis turnos</h1>
          <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-md shadow-sm">
            <span className="material-symbols-outlined text-[36px] text-light-secondary" aria-hidden="true">
              event_available
            </span>
            <p className="font-body text-body-md text-light-on-surface-variant">
              Necesitás iniciar sesión con tu cuenta de paciente para consultar o cancelar tus turnos.
            </p>
            <Link to="/ingresar" className={primaryLink}>
              Ingresá para ver tus turnos
            </Link>
          </div>
        </section>
      ) : user.role !== 'Patient' ? (
        <section className="flex flex-col gap-gutter-lg">
          <h1 className="font-headline text-headline-lg text-light-primary">Mis turnos</h1>
          <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
            <span className="material-symbols-outlined text-[36px] text-light-on-surface-variant" aria-hidden="true">
              info
            </span>
            <p className="font-body text-body-md text-light-on-surface-variant">Esta sección es para pacientes.</p>
          </div>
        </section>
      ) : (
        <PatientList key={user.userId} session={session} />
      )}
    </main>
  )
}

function PatientList({ session }: { session: AuthSession }) {
  const [rows, setRows] = useState<Appointment[] | null>(null)
  const [error, setError] = useState('')
  const [selected, setSelected] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [notice, setNotice] = useState('')
  const [version, setVersion] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      const response = await session.authorizedFetch('/api/appointments/me', {}, controller.signal)
      if (!response.ok) throw new Error()
      const result: Appointment[] = await response.json()
      if (!controller.signal.aborted) setRows(result)
    }
    load().catch(() => { if (!controller.signal.aborted) setError('No pudimos cargar tus turnos.') })
    return () => controller.abort()
  }, [session, version])

  function refresh() {
    setRows(null)
    setError('')
    setSelected(null)
    setVersion(value => value + 1)
  }

  async function cancel(id: string) {
    setSaving(true)
    setNotice('')
    try {
      const response = await session.authorizedFetch('/api/appointments/me/' + id + '/cancel', { method: 'POST' })
      if (response.ok) setNotice('Turno cancelado.')
      else if (response.status === 409) setNotice('El turno ya empezó y no se puede cancelar.')
      else throw new Error()
      refresh()
    } catch {
      setNotice('No pudimos confirmar la cancelación. Actualizá la lista y volvé a intentar.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="flex flex-col gap-gutter-lg">
      <header className="flex flex-col md:flex-row md:items-center justify-between gap-gutter-md">
        <div className="flex flex-col gap-gutter-xs">
          <h1 className="font-headline text-headline-lg text-light-primary">Mis turnos</h1>
          <p className="font-body text-body-md text-light-on-surface-variant flex items-center gap-1.5 flex-wrap">
            <span className="material-symbols-outlined text-[18px] text-light-secondary" aria-hidden="true">
              schedule
            </span>
            <span>Horarios de Argentina</span>
            {rows !== null && (
              <span className="tabular-nums font-semibold text-light-on-surface">
                · {rows.length} {rows.length === 1 ? 'turno' : 'turnos'}
              </span>
            )}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-gutter-sm">
          <Link to="/profesionales" className={primaryLink}>
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              calendar_add_on
            </span>
            <span>Reservar nuevo turno</span>
          </Link>
          <button type="button" className={secondaryButton} disabled={saving} onClick={refresh}>
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
              refresh
            </span>
            <span>Actualizar</span>
          </button>
        </div>
      </header>

      <p
        role="status"
        className={
          notice
            ? 'rounded-lg border border-light-outline-variant bg-soft-blue px-gutter-md py-gutter-sm font-body text-body-md text-on-soft-blue'
            : 'sr-only'
        }
      >
        {notice}
      </p>

      {error ? (
        <div
          role="alert"
          className="bg-light-error-container/50 rounded-lg border border-light-error/30 p-gutter-lg flex items-center gap-gutter-md text-light-on-error-container"
        >
          <span className="material-symbols-outlined text-[24px] shrink-0" aria-hidden="true">
            error
          </span>
          <p className="font-body text-body-md">{error}</p>
        </div>
      ) : rows === null ? (
        <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-sm shadow-sm">
          <span className="material-symbols-outlined text-[32px] text-light-secondary" aria-hidden="true">
            hourglass_top
          </span>
          <p className="font-body text-body-md text-light-on-surface-variant">Cargando turnos…</p>
        </div>
      ) : rows.length === 0 ? (
        <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-xl text-center flex flex-col items-center gap-gutter-md shadow-sm">
          <span className="material-symbols-outlined text-[36px] text-light-on-surface-variant" aria-hidden="true">
            calendar_month
          </span>
          <p className="font-headline text-title-lg text-light-primary">Todavía no tenés turnos.</p>
          <p className="font-body text-body-md text-light-on-surface-variant">
            Explorá el catálogo de profesionales para reservar tu próxima consulta.
          </p>
          <Link to="/profesionales" className={primaryLink}>
            Buscar profesionales
          </Link>
        </div>
      ) : (
        <ul className="grid grid-cols-1 md:grid-cols-2 gap-gutter-lg">
          {rows.map(row => {
            const canCancel = row.status === 'Confirmed' && Date.parse(row.startsAtUtc) > Date.now()
            return (
              <li
                key={row.id}
                className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant p-gutter-lg shadow-sm flex flex-col justify-between gap-gutter-md"
              >
                <div className="flex items-start justify-between gap-gutter-sm">
                  <div className="flex items-center gap-gutter-md min-w-0">
                    <div className="w-11 h-11 rounded-full bg-soft-blue text-light-primary flex items-center justify-center shrink-0">
                      <span className="material-symbols-outlined text-[22px]" aria-hidden="true">
                        person
                      </span>
                    </div>
                    <h2 className="font-headline text-title-lg text-light-primary truncate">
                      {row.professionalName ?? 'Profesional'}
                    </h2>
                  </div>
                  <span className={`px-2.5 py-0.5 rounded-full font-label text-label-md shrink-0 ${statusBadgeStyles[row.status]}`}>
                    {appointmentStatusLabel[row.status]}
                  </span>
                </div>

                <div className="bg-light-surface-container-low rounded-md px-gutter-md py-gutter-sm flex flex-wrap items-center justify-between gap-gutter-sm">
                  <div className="flex items-center gap-1.5 font-body text-body-md text-light-on-surface-variant">
                    <span className="material-symbols-outlined text-[18px] text-light-secondary shrink-0" aria-hidden="true">
                      calendar_today
                    </span>
                    <time dateTime={row.startsAtUtc}>{date.format(new Date(row.startsAtUtc))}</time>
                  </div>

                  {canCancel && selected !== row.id && (
                    <button
                      type="button"
                      className="rounded border border-light-error/40 bg-light-surface-container-lowest px-3 py-1.5 font-label text-label-md text-light-error hover:bg-light-error-container/40 transition-colors duration-state-change cursor-pointer disabled:opacity-50"
                      disabled={saving}
                      onClick={() => setSelected(row.id)}
                    >
                      Cancelar turno
                    </button>
                  )}
                </div>

                {canCancel && selected === row.id && (
                  <div className="rounded-md border border-light-error/30 bg-light-error-container/25 p-gutter-md flex flex-col gap-gutter-sm">
                    <p className="font-body text-body-md text-light-on-surface">
                      ¿Querés cancelar este turno y liberar el horario?
                    </p>
                    <div className="flex flex-wrap items-center gap-gutter-sm">
                      <button
                        type="button"
                        className="rounded bg-light-error px-3 py-1.5 font-label text-label-md text-light-on-error hover:opacity-90 transition-opacity cursor-pointer disabled:opacity-50"
                        disabled={saving}
                        onClick={() => void cancel(row.id)}
                      >
                        Confirmar cancelación
                      </button>
                      <button
                        type="button"
                        className="rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-1.5 font-label text-label-md text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50"
                        disabled={saving}
                        onClick={() => setSelected(null)}
                      >
                        Conservar turno
                      </button>
                    </div>
                  </div>
                )}
              </li>
            )
          })}
        </ul>
      )}
    </section>
  )
}
