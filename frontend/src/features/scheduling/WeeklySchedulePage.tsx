import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, Navigate } from 'react-router'
import { useSession } from '../identity/SessionContext'
import { usePageTitle } from '../../lib/usePageTitle'
import { isWorkingTime, readWeek, summarize, validate, weekdays, type Interval } from './schedule'
import { WorkingTimeInput } from './WorkingTimeInput'

const endpoint = '/api/scheduling/me/weekly-schedule'
const card = 'rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-md'
const secondary = 'rounded border border-light-outline-variant px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue focus-visible:ring-2 focus-visible:ring-light-secondary disabled:opacity-60'
const primary = 'rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container focus-visible:ring-2 focus-visible:ring-light-secondary disabled:opacity-60'

export function WeeklySchedulePage() {
  const { user } = useSession()
  usePageTitle('Mi horario de atención')
  if (!user) return <Navigate to="/ingresar" replace />
  if (user.role !== 'Professional') {
    return (
      <main className="flex-1 w-full max-w-[1280px] mx-auto px-page-margin py-gutter-xl">
        <h1 className="font-headline text-headline-lg text-light-primary">Mi horario de atención</h1>
        <p role="alert" className="mt-3 text-light-on-surface">No tenés permiso para acceder a este horario.</p>
        <Link to="/" className="mt-4 inline-block text-light-secondary underline">Volver al inicio</Link>
      </main>
    )
  }
  return <WeeklyScheduleEditor key={user.userId} />
}

function WeeklyScheduleEditor() {
  const { session } = useSession()
  const [saved, setSaved] = useState<Interval[] | null>(null)
  const [draft, setDraft] = useState<Interval[]>([])
  const [loadAttempt, setLoadAttempt] = useState(0)
  const [loadError, setLoadError] = useState('')
  const [notice, setNotice] = useState('')
  const [saveError, setSaveError] = useState('')
  const [saving, setSaving] = useState(false)
  const pending = useRef<AbortController | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    session.requestProtected(endpoint, { method: 'GET' }, controller.signal)
      .then(readWeek)
      .then((week) => {
        if (controller.signal.aborted) return
        setSaved(week.intervals)
        setDraft(week.intervals)
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) setLoadError(message(error))
      })
    return () => controller.abort()
  }, [session, loadAttempt])
  useEffect(() => () => pending.current?.abort(), [])

  const errors = validate(draft)
  const invalid = Object.keys(errors).length > 0
  const dirty = saved !== null && JSON.stringify(draft) !== JSON.stringify(saved)
  const totals = invalid ? null : summarize(draft)

  function change(next: Interval[]) {
    setDraft(next)
    setNotice('')
    setSaveError('')
  }

  function add(dayOfWeek: number) {
    change([...draft, { dayOfWeek, startTime: '', endTime: '' }])
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!dirty || invalid || pending.current) return
    if (!draft.length && saved?.length && !window.confirm('¿Querés borrar todo el horario de atención?')) return
    const controller = new AbortController()
    pending.current = controller
    setSaving(true)
    setSaveError('')
    setNotice('')
    try {
      const result = readWeek(await session.requestProtected(endpoint, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ intervals: draft }),
      }, controller.signal))
      if (controller.signal.aborted) return
      setSaved(result.intervals)
      setDraft(result.intervals)
      setNotice('Horario guardado.')
    } catch (error) {
      if (!controller.signal.aborted) setSaveError(message(error))
    } finally {
      pending.current = null
      if (!controller.signal.aborted) setSaving(false)
    }
  }

  function discard() {
    if (saved && dirty && window.confirm('¿Querés descartar los cambios sin guardar?')) {
      change(saved)
    }
  }

  return (
    <main className="flex-1 w-full max-w-[1280px] mx-auto px-page-margin py-gutter-xl">
      <h1 className="font-headline text-headline-lg text-light-primary">Mi horario de atención</h1>
      <p className="mt-2 text-body-md text-light-on-surface-variant">Configurá las franjas en las que atendés cada semana.</p>
      <p className="mt-1 text-body-sm text-light-on-surface-variant">Zona horaria: Argentina (Buenos Aires).</p>
      {saved === null ? (
        <div className={`mt-gutter-md ${card}`}>
          {loadError ? (
            <>
              <p role="alert" className="text-light-error">{loadError}</p>
              <button type="button" className={`mt-3 ${secondary}`} onClick={() => {
                setLoadError('')
                setLoadAttempt((n) => n + 1)
              }}>Reintentar</button>
            </>
          ) : <p role="status">Cargando el horario…</p>}
        </div>
      ) : (
        <form className="mt-gutter-lg flex flex-col gap-gutter-md" onSubmit={save} aria-busy={saving} noValidate>
          <section aria-label="Resumen semanal" className={`${card} grid gap-gutter-sm sm:grid-cols-2`}>
            <div>
              <p className="font-label text-label-md text-light-on-surface-variant">Horas de atención semanales</p>
              <p className="font-headline text-title-lg text-light-primary">{totals ?
                `${Math.floor(totals.minutes / 60)} h ${totals.minutes % 60} min` : '—'}</p>
            </div>
            <div>
              <p className="font-label text-label-md text-light-on-surface-variant">Capacidad teórica semanal</p>
              <p className="font-headline text-title-lg text-light-primary">{totals ? `${totals.slots} turnos de 30 min` : '—'}</p>
            </div>
            <p className="text-body-sm text-light-on-surface-variant sm:col-span-2">La capacidad teórica no indica turnos disponibles.</p>
          </section>
          {!draft.length && <p className="text-body-md text-light-on-surface-variant">No hay franjas de atención en esta semana.</p>}
          <fieldset disabled={saving} className="min-w-0 grid items-start gap-gutter-md lg:grid-cols-2">
            <legend className="sr-only">Franjas semanales</legend>
            {weekdays.map((day, i) => {
              const dayOfWeek = i + 1
              const rows = draft.map((interval, index) => ({ interval, index })).filter(({ interval }) => interval.dayOfWeek === dayOfWeek)
              const enabled = rows.length > 0
              return (
                <section key={day} className={card} aria-labelledby={`weekday-${dayOfWeek}`}>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h2 id={`weekday-${dayOfWeek}`} className="font-headline text-title-lg text-light-primary">{day}</h2>
                    <label className="inline-flex items-center gap-2 font-label text-label-md text-light-on-surface">
                      <input type="checkbox" checked={enabled} aria-label={`Habilitar ${day}`}
                        className="accent-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary"
                        onChange={() => enabled ? change(draft.filter((row) => row.dayOfWeek !== dayOfWeek)) : add(dayOfWeek)} />
                      {enabled ? 'Habilitado' : 'Sin atención'}
                    </label>
                  </div>
                  {rows.map(({ interval, index }, rowIndex) => {
                    const rangeError = isWorkingTime(interval.startTime) && isWorkingTime(interval.endTime) ? errors[index] : undefined
                    return (
                      <div key={index} className="mt-3">
                        <div className="grid grid-cols-2 items-end gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto]">
                          {(['startTime', 'endTime'] as const).map((key) => (
                            <label key={key} className="min-w-0 font-label text-label-md">
                              {key === 'startTime' ? 'Desde' : 'Hasta'}
                              <WorkingTimeInput id={`interval-${index}-${key}`} value={interval[key]}
                                label={`${day}, franja ${rowIndex + 1}, ${key === 'startTime' ? 'desde' : 'hasta'}`}
                                intervalErrorId={rangeError ? `interval-error-${index}` : undefined}
                                onChange={(value) => change(draft.map((row, at) => at === index ? { ...row, [key]: value } : row))} />
                            </label>
                          ))}
                          <button type="button" className={`col-span-2 sm:col-span-1 ${secondary}`}
                            aria-label={`Quitar franja ${rowIndex + 1} de ${day}`}
                            onClick={() => change(draft.filter((_, at) => at !== index))}>Quitar</button>
                        </div>
                        {rangeError && <p id={`interval-error-${index}`} className="mt-1 text-body-sm text-light-error">{rangeError}</p>}
                      </div>
                    )
                  })}
                  {enabled && <button type="button" className="mt-3 text-light-secondary underline font-label text-label-md focus-visible:ring-2 focus-visible:ring-light-secondary"
                    aria-label={`Agregar franja a ${day}`} onClick={() => add(dayOfWeek)}>Agregar franja</button>}
                </section>
              )
            })}
          </fieldset>
          <div className={`${card} flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between`}>
            <div className="text-body-md">
              <p role="status">{notice || (dirty ? 'Hay cambios sin guardar.' : 'Sin cambios pendientes.')}</p>
              {saveError && <p role="alert" className="text-light-error">{saveError}</p>}
            </div>
            <div className="flex flex-col gap-2 sm:flex-row">
              <button type="button" className={secondary} onClick={discard} disabled={!dirty || saving}>Descartar cambios</button>
              <button type="submit" className={primary} disabled={!dirty || invalid || saving}>{saving ? 'Guardando…' : 'Guardar horario'}</button>
            </div>
          </div>
        </form>
      )}
    </main>
  )
}

function message(error: unknown) {
  return error instanceof Error ? error.message : 'No pudimos completar la solicitud.'
}
