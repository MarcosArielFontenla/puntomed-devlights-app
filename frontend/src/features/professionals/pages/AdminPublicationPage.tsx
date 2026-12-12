import { useEffect, useRef, useState } from 'react'
import { usePageTitle } from '../../../lib/usePageTitle'
import { useSession } from '../../identity/SessionContext'
import { changePublication, listAdminProfessionals, type AdminProfessional } from '../adminPublication'

import { CreateProfessionalForm } from '../components/CreateProfessionalForm'

export function AdminPublicationPage() {
  usePageTitle('Publicación de profesionales')
  const { session } = useSession()
  const [creating, setCreating] = useState(false)
  const [profiles, setProfiles] = useState<AdminProfessional[] | null>(null)
  const [selected, setSelected] = useState<AdminProfessional | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [revision, setRevision] = useState(0)
  const mutation = useRef<AbortController | null>(null)

  useEffect(() => () => mutation.current?.abort(), [])
  useEffect(() => {
    const controller = new AbortController()
    listAdminProfessionals(session, controller.signal).then(items => {
      if (!controller.signal.aborted) setProfiles(items)
    }).catch(err => {
      if (!controller.signal.aborted) setError(err instanceof Error ? err.message : 'No pudimos cargar los perfiles.')
    })
    return () => controller.abort()
  }, [session, revision])

  function refresh() {
    setProfiles(null)
    setSelected(null)
    setError('')
    setRevision(value => value + 1)
  }

  async function confirm(profile: AdminProfessional) {
    if (mutation.current) return
    const controller = new AbortController()
    mutation.current = controller
    setSaving(true)
    setError('')
    try {
      await changePublication(session, profile.id, !profile.isPublished, controller.signal)
      if (controller.signal.aborted) return
      setNotice('El perfil de ' + profile.name + (profile.isPublished ? ' dejó de estar publicado.' : ' quedó publicado.'))
      refresh()
    } catch (err) {
      if (!controller.signal.aborted) setError(err instanceof Error ? err.message : 'No pudimos guardar la publicación.')
    } finally {
      mutation.current = null
      if (!controller.signal.aborted) setSaving(false)
    }
  }

  return (
    <section aria-labelledby="publication-title" className="space-y-4">
      <h2 id="publication-title" className="font-headline text-title-lg text-light-primary">Publicación de profesionales</h2>
      {creating ? <CreateProfessionalForm onCancel={() => setCreating(false)} onCreated={profile => {
        setCreating(false)
        setNotice(profile.name + ' se creó sin publicar.')
        refresh()
      }} /> : <button type="button" className="rounded border px-4 py-2"
        onClick={() => { setCreating(true); setNotice('') }}>Crear profesional</button>}
      {notice && <p role="status">{notice}</p>}
      {error && <div role="alert" className="space-y-2">
        <p>{error}</p>
        <button type="button" onClick={refresh} className="underline">Actualizar listado</button>
      </div>}
      {profiles === null && !error && <p role="status">Cargando perfiles…</p>}
      {profiles?.length === 0 && <p>Todavía no hay perfiles profesionales.</p>}
      {profiles && profiles.length > 0 && (
        <ul className="grid gap-4">
          {profiles.map(profile => (
            <li key={profile.id} className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-md">
              <h3 className="font-headline text-title-md">{profile.name}</h3>
              <p>{profile.specialty.name ?? 'Especialidad sin referencia'} · {profile.establishment.name ?? 'Establecimiento sin referencia'}</p>
              <p className="text-body-sm">{profile.isActive ? 'Activo' : 'Inactivo'} · {profile.isPublished ? 'Publicado' : 'Sin publicar'}</p>
              {selected?.id === profile.id ? (
                <div className="mt-3 space-y-2">
                  <p>{profile.isPublished ? '¿Despublicar' : '¿Publicar'} a {profile.name}?</p>
                  <div className="flex gap-4">
                    <button type="button" disabled={saving} onClick={() => confirm(profile)}
                      className="rounded bg-light-primary px-4 py-2 text-light-on-primary disabled:opacity-50">
                      {saving ? 'Guardando…' : 'Confirmar'}
                    </button>
                    <button type="button" disabled={saving} onClick={() => setSelected(null)}>Cancelar</button>
                  </div>
                </div>
              ) : (
                <button type="button" disabled={saving || (!profile.isActive && !profile.isPublished)}
                  onClick={() => { setSelected(profile); setNotice(''); setError('') }}
                  className="mt-3 rounded border border-light-outline-variant px-4 py-2 hover:bg-soft-blue disabled:opacity-50">
                  {profile.isPublished ? 'Despublicar' : 'Publicar'}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
