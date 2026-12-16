import { useState, type FormEvent } from 'react'
import type { Catalog, Entry, Locality } from './api'

const inputClass = 'mt-1 w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 font-body text-body-md text-light-on-surface focus:border-light-primary focus:outline-none'
const labelClass = 'block font-label text-label-lg text-light-on-surface'
export const actionClass = 'inline-flex items-center justify-center rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2 font-label text-label-lg text-light-primary hover:bg-soft-blue transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'
export const primaryActionClass = 'inline-flex items-center justify-center rounded bg-light-primary px-4 py-2 font-label text-label-lg text-light-on-primary hover:bg-light-primary-container transition-colors duration-state-change cursor-pointer disabled:opacity-50 disabled:cursor-not-allowed'

type Props = {
  catalog: Catalog
  entry?: Entry
  localities: Locality[]
  pending: boolean
  onSave: (values: Record<string, string | boolean | null>) => void
  onCancel: () => void
}

export function CatalogForm({ catalog, entry, localities, pending, onSave, onCancel }: Props) {
  const center = entry && 'address' in entry ? entry : undefined
  const [name, setName] = useState(entry?.name ?? '')
  const [province, setProvince] = useState(entry && 'province' in entry ? entry.province : '')
  const [address, setAddress] = useState(center?.address ?? '')
  const [phone, setPhone] = useState(center?.phone ?? '')
  const [email, setEmail] = useState(center?.email ?? '')
  const [localityId, setLocalityId] = useState(center?.localityId ?? '')
  const [emergency24h, setEmergency24h] = useState(center?.hasEmergency24h ?? false)

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const values: Record<string, string | boolean | null> = { name: name.trim() }
    if (catalog === 'localities') values.province = province.trim()
    if (catalog === 'establishments') Object.assign(values, { address: address.trim(), phone: phone.trim(), email: email.trim() || null, localityId, hasEmergency24h: emergency24h })
    onSave(values)
  }

  return (
    <form aria-label={entry ? 'Editar registro' : 'Crear registro'} onSubmit={submit}
      className="rounded-lg border border-light-outline-variant bg-light-surface-container-lowest p-gutter-lg shadow-sm">
      <fieldset disabled={pending} className="grid gap-gutter-md sm:grid-cols-2">
        <legend className="mb-4 font-headline text-title-lg text-light-primary">{entry ? 'Editar registro' : 'Crear registro'}</legend>
        <label className={labelClass}>Nombre<input autoFocus={catalog === 'specialties' && !!entry} pattern={catalog === 'specialties' ? '.*\\S.*' : undefined} className={inputClass} required maxLength={catalog === 'establishments' ? 200 : 100} value={name} onChange={e => setName(e.target.value)} /></label>
        {catalog === 'localities' && <label className={labelClass}>Provincia<input className={inputClass} required maxLength={100} value={province} onChange={e => setProvince(e.target.value)} /></label>}
        {catalog === 'establishments' && <>
          <label className={labelClass}>Localidad<select className={inputClass} required value={localityId} onChange={e => setLocalityId(e.target.value)}>
            <option value="">Seleccioná una localidad</option>
            {localities.filter(l => l.isActive || l.id === center?.localityId).map(l =>
              <option key={l.id} value={l.id} disabled={!l.isActive}>{l.name}, {l.province}{l.isActive ? '' : ' (inactiva)'}</option>)}
          </select></label>
          <label className={labelClass}>Dirección<input className={inputClass} required maxLength={250} value={address} onChange={e => setAddress(e.target.value)} /></label>
          <label className={labelClass}>Teléfono<input className={inputClass} required type="tel" maxLength={40} value={phone} onChange={e => setPhone(e.target.value)} /></label>
          <label className={labelClass}>Correo electrónico (opcional)<input className={inputClass} type="email" maxLength={150} value={email} onChange={e => setEmail(e.target.value)} /></label>
          <label className="flex items-center gap-2 font-body text-body-md text-light-on-surface-variant sm:col-span-2">
            <input type="checkbox" checked={emergency24h} onChange={e => setEmergency24h(e.target.checked)} />
            Declara guardia de 24 hs (dato ficticio de demostración)
          </label>
        </>}
        <div className="flex gap-2 pt-2 sm:col-span-2">
          <button type="submit" className={primaryActionClass}>{pending ? 'Guardando…' : 'Guardar'}</button>
          <button type="button" className={actionClass} onClick={onCancel}>Cancelar</button>
        </div>
      </fieldset>
    </form>
  )
}