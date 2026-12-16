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

const control = 'mt-1 block w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 font-body text-body-md text-light-on-surface focus:border-light-primary focus:outline-none'
const labelClass = 'block font-label text-label-lg text-light-on-surface'

export function RegistrationFields({ number, jurisdiction }: { number?: string | null; jurisdiction?: string | null }) {
  return <>
    <label className={labelClass}>Matrícula
      <input className={control} name="registrationNumber" defaultValue={number ?? ''} required maxLength={30}
        pattern="[A-Za-z0-9][A-Za-z0-9.\/\-]*" title="Letras, números, punto, barra o guion" />
    </label>
    <label className={labelClass}>Jurisdicción
      <input className={control} name="jurisdiction" defaultValue={jurisdiction ?? ''} required maxLength={80}
        pattern="[\p{L}][\p{L} .'\-]*" title="Ingresá el nombre de la jurisdicción" />
    </label>
  </>
}

export function CreateProfessionalForm({ onCancel, onCreated }: {
  onCancel: () => void
  onCreated: (profile: AdminProfessional) => void
}) {
  const { session } = useSession()
  const { state, retry } = useApiData(loadOptions)
  const pending = useRef<AbortController | null>(null)
  const dropdownRef = useRef<HTMLDivElement | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState('')
  const [coveragesOpen, setCoveragesOpen] = useState(false)
  const [selectedCoverages, setSelectedCoverages] = useState<string[]>([])
  useEffect(() => () => pending.current?.abort(), [])
  useEffect(() => {
    if (!coveragesOpen) return
    function onPointerDown(event: PointerEvent) {
      if (dropdownRef.current && !dropdownRef.current.contains(event.target as Node)) {
        setCoveragesOpen(false)
      }
    }
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setCoveragesOpen(false)
    }
    document.addEventListener('pointerdown', onPointerDown)
    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('pointerdown', onPointerDown)
      document.removeEventListener('keydown', onKeyDown)
    }
  }, [coveragesOpen])

  function toggleCoverage(id: string) {
    setSelectedCoverages(prev => prev.includes(id) ? prev.filter(item => item !== id) : [...prev, id])
  }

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
        registrationNumber: value('registrationNumber'), jurisdiction: value('jurisdiction'),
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

  return <section className="space-y-gutter-md rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg shadow-sm">
    <div className="space-y-1">
      <h3 className="font-headline text-title-lg text-light-primary">Crear profesional</h3>
      <p className="font-body text-body-sm text-light-on-surface-variant">El perfil se crea sin publicar. El correo de acceso es privado.</p>
    </div>
    <AsyncContent state={state} onRetry={retry} isEmpty={() => false} emptyMessage="">
      {({ specialties, centers, coverages }) => <form onSubmit={submit}>
        <fieldset disabled={saving} className="grid gap-gutter-md sm:grid-cols-2">
          <label className={labelClass}>Nombre visible<input className={control} name="name" maxLength={150} required /></label>
          <label className={labelClass}>Correo de acceso<input className={control} name="email" type="email" maxLength={256} required /></label>
          <label className={labelClass}>Contraseña inicial<input className={control} name="password" type="password" autoComplete="new-password" minLength={15} maxLength={128} required /></label>
          <label className={labelClass}>Confirmar contraseña<input className={control} name="confirmation" type="password" autoComplete="new-password" required /></label>
          <label className={labelClass}>Contacto público del perfil<input className={control} name="contact" maxLength={150} required /></label>
          <RegistrationFields />
          <label className={labelClass}>Especialidad<select className={control} name="specialtyId" required defaultValue="">
            <option value="">Elegí una especialidad</option>
            {specialties.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
          </select></label>
          <label className={labelClass}>Establecimiento<select className={control} name="establishmentId" required defaultValue="">
            <option value="">Elegí un establecimiento</option>
            {centers.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select></label>
          <div>
            <span className={labelClass}>Coberturas aceptadas</span>
            <div ref={dropdownRef} className="relative mt-1">
              <button
                type="button"
                aria-expanded={coveragesOpen}
                aria-haspopup="true"
                onClick={() => setCoveragesOpen(open => !open)}
                className={control + ' mt-0 flex items-center justify-between gap-2 text-left cursor-pointer'}
              >
                <span className="truncate">
                  {selectedCoverages.length === 0
                    ? 'Elegí coberturas'
                    : coverages.filter(c => selectedCoverages.includes(c.id)).map(c => c.name).join(', ')}
                </span>
                <span className="material-symbols-outlined text-[20px] text-light-on-surface-variant shrink-0" aria-hidden="true">
                  {coveragesOpen ? 'expand_less' : 'expand_more'}
                </span>
              </button>
              <div className={(coveragesOpen ? 'block ' : 'hidden ') + 'absolute z-20 mt-1 max-h-56 w-full overflow-auto rounded-md border border-light-outline-variant bg-light-surface-container-lowest p-2 shadow-md'}>
                {coverages.length === 0 ? (
                  <p className="px-2 py-1.5 font-body text-body-sm text-light-on-surface-variant">No hay coberturas disponibles.</p>
                ) : (
                  coverages.map(c => (
                    <label key={c.id} className="flex items-center gap-2 rounded px-2 py-1.5 font-body text-body-md text-light-on-surface hover:bg-soft-blue cursor-pointer">
                      <input
                        type="checkbox"
                        name="coverageIds"
                        value={c.id}
                        checked={selectedCoverages.includes(c.id)}
                        onChange={() => toggleCoverage(c.id)}
                      />
                      <span>{c.name}</span>
                    </label>
                  ))
                )}
              </div>
            </div>
          </div>
          <label className="inline-flex items-center gap-2 font-body text-body-md text-light-on-surface cursor-pointer sm:col-span-2">
            <input type="checkbox" name="acceptsPrivateCare" /> Acepta atención particular
          </label>
          {error && <p role="alert" className="rounded-lg border border-light-error/30 bg-light-error-container px-4 py-3 font-body text-body-md text-light-on-error-container sm:col-span-2">{error}</p>}
          <div className="flex flex-wrap gap-2 pt-2 sm:col-span-2">
            <button className="inline-flex items-center justify-center rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed" type="submit">{saving ? 'Guardando…' : 'Guardar profesional'}</button>
            <button type="button" disabled={saving} onClick={onCancel} className="inline-flex items-center justify-center rounded border border-light-outline-variant bg-light-surface-container-lowest px-4 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed">Cancelar alta</button>
          </div>
        </fieldset>
      </form>}
    </AsyncContent>
  </section>
}
