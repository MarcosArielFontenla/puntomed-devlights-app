import { useEffect, useRef, useState, type FormEvent } from 'react'
import { AsyncContent } from '../../../components/AsyncContent'
import { useApiData } from '../../../lib/useApiData'
import { getCoverages, getEstablishments, getSpecialties } from '../../directory/api'
import { useSession } from '../../identity/SessionContext'
import { createProfessional, type AdminProfessional } from '../adminPublication'

async function loadOptions(signal: AbortSignal) {
  const [specialties, centers, coverages] = await Promise.all([
    getSpecialties(signal), getEstablishments(signal), getCoverages(signal),
  ])
  return { specialties, centers, coverages }
}

const control = 'block w-full rounded border border-light-outline-variant p-2'

export function CreateProfessionalForm({ onCancel, onCreated }: {
  onCancel: () => void
  onCreated: (profile: AdminProfessional) => void
}) {
  const { session } = useSession()
  const { state, retry } = useApiData(loadOptions)
  const pending = useRef<AbortController | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  useEffect(() => () => pending.current?.abort(), [])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending.current) return
    const form = event.currentTarget
    const data = new FormData(form)
    const value = (key: string) => String(data.get(key) ?? '')
    if (value('password') !== value('confirmation')) {
      setError('Las contraseñas deben coincidir.')
      return
    }
    const coverageIds = data.getAll('coverageIds').map(String)
    const acceptsPrivateCare = data.has('acceptsPrivateCare')
    if (!coverageIds.length && !acceptsPrivateCare) {
      setError('Seleccioná una cobertura o atención particular.')
      return
    }
    const controller = new AbortController()
    pending.current = controller
    setSaving(true)
    setError('')
    try {
      const profile = await createProfessional(session, {
        name: value('name'), email: value('email'), contact: value('contact'), password: value('password'),
        specialtyId: value('specialtyId'), establishmentId: value('establishmentId'), coverageIds, acceptsPrivateCare,
      }, controller.signal)
      if (!controller.signal.aborted) onCreated(profile)
    } catch (err) {
      if (!controller.signal.aborted) setError(err instanceof Error ? err.message : 'No pudimos crear el perfil.')
    } finally {
      for (const input of form.querySelectorAll<HTMLInputElement>('input[type=password]')) input.value = ''
      pending.current = null
      if (!controller.signal.aborted) setSaving(false)
    }
  }

  return <section className="space-y-3 rounded-lg border p-gutter-md">
    <h3 className="font-headline text-title-md">Crear profesional</h3>
    <p>El perfil se crea sin publicar. El correo de acceso es privado.</p>
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {({ specialties, centers, coverages }) => <form onSubmit={submit}>
        <fieldset disabled={saving} className="grid gap-3 sm:grid-cols-2">
          <label>Nombre visible<input className={control} name="name" maxLength={150} required /></label>
          <label>Correo de acceso<input className={control} name="email" type="email" maxLength={256} required /></label>
          <label>Contraseña inicial<input className={control} name="password" type="password" autoComplete="new-password" minLength={15} maxLength={128} required /></label>
          <label>Confirmar contraseña<input className={control} name="confirmation" type="password" autoComplete="new-password" required /></label>
          <label>Contacto público del perfil<input className={control} name="contact" maxLength={150} required /></label>
          <label>Especialidad<select className={control} name="specialtyId" required defaultValue="">
            <option value="">Elegí una especialidad</option>
            {specialties.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
          </select></label>
          <label>Establecimiento<select className={control} name="establishmentId" required defaultValue="">
            <option value="">Elegí un establecimiento</option>
            {centers.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select></label>
          <fieldset><legend>Coberturas aceptadas</legend>
            {coverages.map(c => <label className="block" key={c.id}><input type="checkbox" name="coverageIds" value={c.id} /> {c.name}</label>)}
            <label className="block"><input type="checkbox" name="acceptsPrivateCare" /> Atención particular</label>
          </fieldset>
          {error && <p role="alert">{error}</p>}
          <button className="rounded bg-light-primary p-2 text-light-on-primary" type="submit">{saving ? 'Guardando…' : 'Guardar profesional'}</button>
        </fieldset>
      </form>}
    </AsyncContent>
    <button type="button" disabled={saving} onClick={onCancel}>Cancelar alta</button>
  </section>
}
