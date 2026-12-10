import { useCallback, useEffect, useRef, useState } from 'react'
import { usePageTitle } from '../../../lib/usePageTitle'
import { useSession } from '../../identity/SessionContext'
import { actionClass, CatalogForm } from './CatalogForm'
import { listCatalogs, writeCatalog, type Catalog, type Catalogs, type Entry } from './api'

const labels: Record<Catalog, string> = {
  specialties: 'Especialidades', localities: 'Localidades', coverages: 'Coberturas', establishments: 'Establecimientos',
}

export function AdminCatalogPage() {
  usePageTitle('Catálogos y establecimientos')
  const { session } = useSession()
  const [catalog, setCatalog] = useState<Catalog>('specialties')
  const [data, setData] = useState<Catalogs | null>(null)
  const [form, setForm] = useState<Entry | 'new' | null>(null)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const lifetime = useRef<AbortController | null>(null)

  const reload = useCallback(async (signal: AbortSignal) => {
    try {
      const latest = await listCatalogs(session, signal)
      if (!signal.aborted) setData(latest)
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

  function choose(next: Catalog) {
    setCatalog(next)
    setForm(null)
    setError('')
    setNotice('')
  }

  return (
    <section className="space-y-gutter-md">
      <div className="flex flex-wrap gap-2" aria-label="Catálogos">
        {(Object.keys(labels) as Catalog[]).map(key => <button type="button" key={key} disabled={pending || !data}
          className={actionClass} aria-pressed={catalog === key} onClick={() => choose(key)}>{labels[key]}</button>)}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-headline text-headline-sm text-light-primary">{labels[catalog]}</h2>
        {data && !form && <button type="button" disabled={pending} className={actionClass} onClick={() => { setForm('new'); setError(''); setNotice('') }}>Agregar registro</button>}
      </div>
      {notice && <p role="status" className="text-light-secondary">{notice}</p>}
      {error && <p role="alert" className="text-light-error">{error}</p>}
      {!data && (error
        ? <button type="button" className={actionClass} onClick={() => { setError(''); if (lifetime.current) void reload(lifetime.current.signal) }}>Reintentar</button>
        : <p role="status">Cargando catálogos…</p>)}
      {data && form && <CatalogForm key={form === 'new' ? 'new' : form.id} catalog={catalog}
        entry={form === 'new' ? undefined : form} localities={data.localities} pending={pending}
        onCancel={() => { setForm(null); setError('') }} onSave={values => void save(form === 'new' ? undefined : form.id, values)} />}
      {data && (data[catalog].length === 0 ? <p>No hay registros en este catálogo.</p> :
        <ul className="divide-y divide-light-outline-variant rounded-lg border border-light-outline-variant bg-light-surface-container-lowest">
          {data[catalog].map(entry => <li key={entry.id} className="flex flex-wrap items-center justify-between gap-3 p-gutter-md">
            <div>
              <strong>{entry.name}</strong>
              {'province' in entry && <p>{entry.province}</p>}
              {'address' in entry && <p>{entry.address} · {data.localities.find(l => l.id === entry.localityId)?.name} · {entry.phone}{entry.email && ' · ' + entry.email}</p>}
              {'hasEmergency24h' in entry && entry.hasEmergency24h && <p>Declara guardia de 24 hs</p>}
              <span className={entry.isActive ? 'text-light-secondary' : 'text-light-on-surface-variant'}>{entry.isActive ? 'Activo' : 'Inactivo'}</span>
            </div>
            <div className="flex gap-2">
              <button type="button" className={actionClass} disabled={pending || !!form} onClick={() => { setForm(entry); setError(''); setNotice('') }}>Editar</button>
              <button type="button" className={actionClass} disabled={pending || !!form}
                onClick={() => void save(entry.id, { isActive: !entry.isActive })}>{entry.isActive ? 'Desactivar' : 'Reactivar'}</button>
            </div>
          </li>)}
        </ul>)}
    </section>
  )
}