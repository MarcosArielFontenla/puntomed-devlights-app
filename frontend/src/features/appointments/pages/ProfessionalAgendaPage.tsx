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
const attendanceButton = 'rounded border border-light-outline-variant px-3 py-2 text-light-primary hover:bg-soft-blue disabled:opacity-50'

export function ProfessionalAgendaPage() {
  const { session, user } = useSession()
  const [day, setDay] = useState(() => dayFormat.format(new Date()))
  const [version, setVersion] = useState(0)
  const refresh = () => setVersion(v => v + 1)
  return <main className="mx-auto max-w-3xl p-6">
    <h1 className="font-headline text-headline-md text-light-primary">Mi agenda</h1>
    {!user ? <Link to="/ingresar">Ingresá para consultar tu agenda</Link>
      : user.role !== 'Professional' ? <p>Esta sección es para profesionales.</p> : <>
        <div className="my-4 flex flex-wrap items-end gap-4">
          <label className="flex flex-col gap-1">Fecha en Argentina
            <input className="rounded border border-light-outline-variant p-2" type="date" value={day} onChange={e => setDay(e.target.value)} />
          </label>
          <button className="rounded border border-light-outline-variant px-4 py-2 text-light-primary hover:bg-soft-blue"
            onClick={refresh}>Actualizar</button>
          {/* Totales de la agenda propia del día elegido, junto al selector de fecha */}
          {day && <AgendaTotals key={[user.userId, day, version].join('/')} session={session} day={day} />}
        </div>
        {day ? <AgendaDay key={[user.userId, day, version].join('/')} session={session} day={day} onSaved={refresh} /> : <p>Elegí una fecha.</p>}
      </>}
  </main>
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

  if (error) return <p role="alert">{error}</p>
  if (!entries) return <p>Cargando agenda…</p>
  if (!entries.length) return <p>No tenés turnos para este día.</p>
  return <>
    {attendanceError && <p role="alert" className="mb-3">{attendanceError}</p>}
    <ol className="space-y-3">
      {entries.map(row => <li key={row.id} className="rounded-lg border border-light-outline-variant p-4" aria-busy={savingId === row.id}>
        <time className="font-semibold" dateTime={row.startsAtUtc}>{time.format(new Date(row.startsAtUtc))}</time>
        <p>{row.patientName ?? 'Paciente'} · {appointmentStatusLabel[row.status]}</p>
        <p className="text-body-sm">Código de reserva: {row.id}</p>
        {row.canRecordAttendance && row.status === 'Confirmed' && <div className="mt-3 flex flex-wrap gap-2">
          <button type="button" className={attendanceButton} disabled={savingId !== null}
            onClick={() => void recordAttendance(row.id, 'Completed')}>Marcar como atendido</button>
          <button type="button" className={attendanceButton} disabled={savingId !== null}
            onClick={() => void recordAttendance(row.id, 'NoShow')}>Marcar como ausente</button>
        </div>}
      </li>)}
    </ol>
  </>
}
