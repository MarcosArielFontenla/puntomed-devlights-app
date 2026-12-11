import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { useSession } from '../../identity/SessionContext'
import type { AuthSession } from '../../identity/session'
import { scheduleZone } from '../../scheduling/schedule'
import { appointmentStatusLabel, type AppointmentStatus } from '../status'

type Appointment = { id: string; startsAtUtc: string; status: AppointmentStatus; professionalName: string | null }
const date = new Intl.DateTimeFormat('es-AR', { dateStyle: 'long', timeStyle: 'short', hourCycle: 'h23', timeZone: scheduleZone })
const button = 'rounded border border-light-outline-variant px-4 py-2 text-light-primary hover:bg-soft-blue'

export function PatientAppointmentsPage() {
  const { session, user } = useSession()
  return <main className="mx-auto max-w-3xl p-6">
    <h1 className="font-headline text-headline-md text-light-primary">Mis turnos</h1>
    {!user ? <Link to="/ingresar">Ingresá para ver tus turnos</Link>
      : user.role !== 'Patient' ? <p>Esta sección es para pacientes.</p>
      : <PatientList key={user.userId} session={session} />}
  </main>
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

  return <>
    <div className="my-4 flex items-center justify-between gap-3">
      <p>Horarios de Argentina</p>
      <button className={button} disabled={saving} onClick={refresh}>Actualizar</button>
    </div>
    <p role="status">{notice}</p>
    {error ? <p role="alert">{error}</p> : rows === null ? <p>Cargando turnos…</p>
      : rows.length === 0 ? <p>Todavía no tenés turnos.</p>
      : <ul className="space-y-3">{rows.map(row => <li key={row.id} className="rounded-lg border border-light-outline-variant p-4">
        <h2 className="font-semibold">{row.professionalName ?? 'Profesional'}</h2>
        <time dateTime={row.startsAtUtc}>{date.format(new Date(row.startsAtUtc))}</time>
        <p>{appointmentStatusLabel[row.status]}</p>
        {row.status === 'Confirmed' && Date.parse(row.startsAtUtc) > Date.now() &&
          (selected === row.id ? <div className="mt-2 space-x-2">
            <p>¿Querés cancelar este turno y liberar el horario?</p>
            <button className={button} disabled={saving} onClick={() => void cancel(row.id)}>Confirmar cancelación</button>
            <button className={button} disabled={saving} onClick={() => setSelected(null)}>Conservar turno</button>
          </div> : <button className={button} disabled={saving} onClick={() => setSelected(row.id)}>Cancelar turno</button>)}
      </li>)}</ul>}
  </>
}
