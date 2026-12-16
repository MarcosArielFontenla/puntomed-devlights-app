import { useEffect, useRef, useState } from 'react'
import { usePageTitle } from '../../../lib/usePageTitle'
import { useSession } from '../../identity/SessionContext'
import { updateRegistration, changePublication, listAdminProfessionals, type AdminProfessional } from '../adminPublication'

import { RegistrationFields, CreateProfessionalForm } from '../components/CreateProfessionalForm'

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

  async function register(id: string, data: FormData) {
    if (mutation.current) return
    const controller = new AbortController()
    mutation.current = controller
    setSaving(true)
    setError('')
    setNotice('')
    try {
      await updateRegistration(session, id, data, controller.signal)
      if (!controller.signal.aborted) {
        setNotice('Matrícula actualizada.')
        refresh()
      }
    } catch (err) {
      if (!controller.signal.aborted) setError(err instanceof Error ? err.message : 'No se pudo guardar.')
    } finally {
      mutation.current = null
      if (!controller.signal.aborted) setSaving(false)
    }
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

  const primaryButton = 'inline-flex items-center justify-center rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'
  const secondaryButton = 'inline-flex items-center justify-center rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'

  return (
    <section aria-labelledby="publication-title" className="space-y-gutter-md">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 id="publication-title" className="font-headline text-headline-sm text-light-primary">Publicación de profesionales</h2>
        {!creating && <button type="button" className={primaryButton}
          onClick={() => { setCreating(true); setNotice('') }}>Crear profesional</button>}
      </div>
      {creating && <CreateProfessionalForm onCancel={() => setCreating(false)} onCreated={profile => {
        setCreating(false)
        setNotice(profile.name + ' se creó sin publicar.')
        refresh()
      }} />}
      {notice && (
        <p role="status" className="flex items-center gap-2 rounded-lg border border-success/30 bg-success-container px-4 py-3 font-body text-body-md text-on-success-container">
          <span className="material-symbols-outlined text-[18px]" aria-hidden="true">check_circle</span>
          <span>{notice}</span>
        </p>
      )}
      {error && (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-light-error/30 bg-light-error-container px-4 py-3 font-body text-body-md text-light-on-error-container">
          <div className="flex items-center gap-2">
            <span className="material-symbols-outlined text-[18px]" aria-hidden="true">error</span>
            <p>{error}</p>
          </div>
          <button type="button" onClick={refresh} className={secondaryButton}>Actualizar listado</button>
        </div>
      )}
      {profiles === null && !error && <p role="status" className="font-body text-body-md text-light-on-surface-variant">Cargando perfiles…</p>}
      {profiles?.length === 0 && (
        <p className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg font-body text-body-md text-light-on-surface-variant">
          Todavía no hay perfiles profesionales.
        </p>
      )}
      {profiles && profiles.length > 0 && (
        <ul className="grid gap-gutter-md">
          {profiles.map(profile => (
            <li key={profile.id} className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-md shadow-sm">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="space-y-1.5">
                  <details>
                    <summary className="cursor-pointer underline">Editar matrícula de {profile.name}</summary>
                    <form className="grid gap-3 py-3" onSubmit={event => {
                      event.preventDefault()
                      void register(profile.id, new FormData(event.currentTarget))
                    }}>
                      <RegistrationFields number={profile.registrationNumber} jurisdiction={profile.jurisdiction} />
                      <button className={secondaryButton} disabled={saving}>Guardar matrícula</button>
                    </form>
                  </details>
                  <div className="flex flex-wrap items-center gap-2">
                    <h3 className="font-headline text-title-md text-light-on-surface">{profile.name}</h3>
                    <span className={'inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 font-label text-label-md ' + (profile.isActive
                      ? 'bg-success-container text-on-success-container'
                      : 'bg-light-error-container text-light-on-error-container')}>
                      <span className="material-symbols-outlined text-[14px]" aria-hidden="true">
                        {profile.isActive ? 'check_circle' : 'cancel'}
                      </span>
                      <span>{profile.isActive ? 'Activo' : 'Inactivo'}</span>
                    </span>
                    <span className={'inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 font-label text-label-md ' + (profile.isPublished
                      ? 'bg-soft-blue text-on-soft-blue'
                      : 'bg-warning-container text-on-warning-container')}>
                      <span className="material-symbols-outlined text-[14px]" aria-hidden="true">
                        {profile.isPublished ? 'public' : 'visibility_off'}
                      </span>
                      <span>{profile.isPublished ? 'Publicado' : 'Sin publicar'}</span>
                    </span>
                  </div>
                  <p className="font-body text-body-sm text-light-on-surface-variant">
                    {profile.specialty.name ?? 'Especialidad sin referencia'} · {profile.establishment.name ?? 'Establecimiento sin referencia'}
                  </p>
                </div>
                {selected?.id !== profile.id && (
                  <button type="button" disabled={saving || (!profile.isActive && !profile.isPublished)}
                    onClick={() => { setSelected(profile); setNotice(''); setError('') }}
                    className={secondaryButton}>
                    {profile.isPublished ? 'Despublicar' : 'Publicar'}
                  </button>
                )}
              </div>
              {selected?.id === profile.id && (
                <div className="mt-4 rounded-md border border-light-outline-variant bg-light-surface-container-low p-gutter-md space-y-3">
                  <p className="font-body text-body-md text-light-on-surface">{profile.isPublished ? '¿Despublicar' : '¿Publicar'} a {profile.name}?</p>
                  <div className="flex flex-wrap gap-2">
                    <button type="button" disabled={saving} onClick={() => confirm(profile)} className={primaryButton}>
                      {saving ? 'Guardando…' : 'Confirmar'}
                    </button>
                    <button type="button" disabled={saving} onClick={() => setSelected(null)} className={secondaryButton}>Cancelar</button>
                  </div>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
