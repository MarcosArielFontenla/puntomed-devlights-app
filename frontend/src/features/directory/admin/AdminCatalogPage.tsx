import { useCallback, useEffect, useRef, useState } from 'react'
import { usePageTitle } from '../../../lib/usePageTitle'
import { useSession } from '../../identity/SessionContext'
import { actionClass, CatalogForm, primaryActionClass } from './CatalogForm'
import { listCatalogs, writeCatalog, type Catalog, type Catalogs, type Entry } from './api'

const labels: Record<Catalog, string> = {
  specialties: 'Especialidades', localities: 'Localidades', coverages: 'Coberturas', establishments: 'Establecimientos',
}

const tabClass = (active: boolean) =>
  'inline-flex items-center justify-center rounded-md border px-3.5 py-2 font-label text-label-lg transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed ' +
  (active
    ? 'border-light-primary bg-soft-blue text-on-soft-blue shadow-xs'
    : 'border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface-variant hover:bg-soft-blue hover:text-light-primary')

const statusBadgeClass = (active: boolean) =>
  'inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 font-label text-label-md ' +
  (active
    ? 'bg-success-container text-on-success-container'
    : 'bg-light-error-container text-light-on-error-container')

export function AdminCatalogPage() {
  usePageTitle('Catálogos y establecimientos')
  const { session } = useSession()
  const [catalog, setCatalog] = useState<Catalog>('specialties')
  const [data, setData] = useState<Catalogs | null>(null)
  const [form, setForm] = useState<Entry | 'new' | null>(null)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const editButton = useRef<HTMLButtonElement | null>(null)
  const inline = catalog === 'specialties' && form && form !== 'new' ? form : null
  useEffect(() => {
    if (!pending && !form && editButton.current) {
      editButton.current.focus()
      editButton.current = null
    }
  }, [form, pending])
  const lifetime = useRef<AbortController | null>(null)

  const reload = useCallback(async (signal: AbortSignal) => {
    try {
      const latest = await listCatalogs(session, signal)
      if (signal.aborted) return
      const editing = editButton.current !== null
      setData(previous => {
        if (!editing || !previous) return latest
        // Un cambio de nombre puede alterar el orden alfabético del servidor.
        const order = new Map(previous.specialties.map((entry, index) => [entry.id, index]))
        const rank = (item: Entry) => order.get(item.id) ?? order.size
        return { ...latest, specialties: [...latest.specialties].sort((a, b) => rank(a) - rank(b)) }
      })
    } catch {
      if (!signal.aborted) {
        setData(null)
        setError('No pudimos cargar los catálogos.')
      }
    }
  }, [session])

  useEffect(() => {
    const controller = new AbortController()
    lifetime.current = controller
    void reload(controller.signal)
    return () => controller.abort()
  }, [reload])

  async function save(id: string | undefined, change: Record<string, string | boolean | null>) {
    const signal = lifetime.current?.signal
    if (!signal || pending) return
    setPending(true)
    setNotice('')
    setError('')
    try {
      await writeCatalog(session, catalog, id, change, signal)
      if (signal.aborted) return
      setForm(null)
      setNotice('Cambios guardados.')
      await reload(signal)
    } catch (err) {
      if (!signal.aborted) setError(err instanceof Error ? err.message : 'No pudimos guardar los cambios.')
    } finally {
      if (!signal.aborted) setPending(false)
    }
  }

  function toggle(entry: Entry) {
    if (pending || form) return
    if (catalog === 'specialties') {
      const action = entry.isActive ? 'Desactivar' : 'Reactivar'
      const effect = entry.isActive
        ? 'Los profesionales asociados dejarán de aparecer en búsquedas y de recibir nuevas reservas.'
        : 'Los perfiles publicados y habilitados podrán volver a aparecer si su sede está activa.'
      if (!window.confirm(`¿${action} «${entry.name}»? ${effect} Los turnos ya confirmados se conservan.`)) return
    }
    void save(entry.id, { isActive: !entry.isActive })
  }

  function choose(next: Catalog) {
    editButton.current = null
    setCatalog(next)
    setForm(null)
    setError('')
    setNotice('')
  }

  return (
    <section className="space-y-gutter-md">
      <div className="flex flex-wrap gap-2" aria-label="Catálogos">
        {(Object.keys(labels) as Catalog[]).map(key => <button type="button" key={key} disabled={pending || !data}
          className={tabClass(catalog === key)} aria-pressed={catalog === key} onClick={() => choose(key)}>{labels[key]}</button>)}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-headline text-headline-sm text-light-primary">{labels[catalog]}</h2>
        {data && !form && <button type="button" disabled={pending} className={primaryActionClass} onClick={() => { setForm('new'); setError(''); setNotice('') }}>Agregar registro</button>}
      </div>
      {notice && (
        <p role="status" className="flex items-center gap-2 rounded-lg border border-success/30 bg-success-container px-4 py-3 font-body text-body-md text-on-success-container">
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">check_circle</span>
          <span>{notice}</span>
        </p>
      )}
      {error && !inline && (
        <p role="alert" className="flex items-center gap-2 rounded-lg border border-light-error/30 bg-light-error-container px-4 py-3 font-body text-body-md text-light-on-error-container">
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">error</span>
          <span>{error}</span>
        </p>
      )}
      {!data && (error
        ? <button type="button" className={actionClass} onClick={() => { setError(''); if (lifetime.current) void reload(lifetime.current.signal) }}>Reintentar</button>
        : <p role="status" className="font-body text-body-md text-light-on-surface-variant">Cargando catálogos…</p>)}
      {data && form && !inline && <CatalogForm key={form === 'new' ? 'new' : form.id} catalog={catalog}
        entry={form === 'new' ? undefined : form} localities={data.localities} pending={pending}
        onCancel={() => { setForm(null); setError('') }} onSave={values => void save(form === 'new' ? undefined : form.id, values)} />}
      {data && (data[catalog].length === 0
        ? <p className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg font-body text-body-md text-light-on-surface-variant">No hay registros en este catálogo.</p>
        : <ul className="divide-y divide-light-outline-variant rounded-lg border border-light-outline-variant bg-light-surface-container-lowest shadow-sm">
          {data[catalog].map(entry => <li key={entry.id} className="flex flex-wrap items-center justify-between gap-3 p-gutter-md">
            <div className="space-y-1">
              <div className="flex flex-wrap items-center gap-2">
                <strong className="font-title text-title-md text-light-on-surface">{entry.name}</strong>
                <span className={statusBadgeClass(entry.isActive)}>
                  <span className="material-symbols-outlined text-[14px]" aria-hidden="true">
                    {entry.isActive ? 'check_circle' : 'cancel'}
                  </span>
                  <span>{entry.isActive ? 'Activo' : 'Inactivo'}</span>
                </span>
                {'hasEmergency24h' in entry && entry.hasEmergency24h && (
                  <span className="inline-flex items-center gap-1 rounded-full bg-soft-mint px-2.5 py-0.5 font-label text-label-md text-on-soft-mint">
                    <span className="material-symbols-outlined text-[14px]" aria-hidden="true">local_hospital</span>
                    <span>Declara guardia de 24 hs</span>
                  </span>
                )}
              </div>
              {'province' in entry && <p className="font-body text-body-sm text-light-on-surface-variant">{entry.province}</p>}
              {'address' in entry && <p className="font-body text-body-sm text-light-on-surface-variant">{entry.address} · {data.localities.find(l => l.id === entry.localityId)?.name} · {entry.phone}{entry.email && ' · ' + entry.email}</p>}
            </div>
            <div className="flex gap-2">
              <button type="button" className={actionClass} disabled={pending || !!form} onClick={event => {
                if (catalog === 'specialties') editButton.current = event.currentTarget
                setForm(entry); setError(''); setNotice('') }}>Editar</button>
              <button type="button" className={actionClass} disabled={pending || !!form}
                onClick={() => toggle(entry)}>{entry.isActive ? 'Desactivar' : 'Reactivar'}</button>
            </div>
            {inline?.id === entry.id && <div className="w-full">
              {error && <p role="alert" className="text-light-error">{error}</p>}
              <CatalogForm entry={entry} catalog={catalog} localities={data.localities} pending={pending}
                onCancel={() => { setForm(null); setError('') }} onSave={values => void save(entry.id, values)} />
            </div>}
          </li>)}
        </ul>)}
    </section>
  )
}