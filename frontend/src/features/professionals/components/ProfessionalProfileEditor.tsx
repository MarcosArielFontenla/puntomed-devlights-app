import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react'
import type { CatalogItem, Establishment } from '../../directory/types'
import { ProfessionalApiError, type ProfessionalProfileField } from '../api'
import type { MyProfessionalProfile, UpdateMyProfessionalProfileRequest } from '../types'

interface ProfessionalProfileEditorProps {
  profile: MyProfessionalProfile
  specialties: CatalogItem[]
  establishments: Establishment[]
  coverages: CatalogItem[]
  onSave: (payload: UpdateMyProfessionalProfileRequest) => Promise<void>
}

interface FormState {
  contact: string
  specialtyId: string
  establishmentId: string
  acceptsPrivateCare: boolean
  coverageIds: string[]
}

function buildInitialState(profile: MyProfessionalProfile): FormState {
  return {
    contact: profile.contact,
    specialtyId: profile.specialty.id,
    establishmentId: profile.establishment.id,
    acceptsPrivateCare: profile.acceptsPrivateCare,
    coverageIds: profile.coverages.map((c) => c.id),
  }
}

const inputClass =
  'w-full rounded border border-light-outline-variant bg-light-surface-container-lowest px-3.5 py-2.5 text-body-md text-light-on-surface placeholder:text-light-outline focus:border-light-secondary focus-visible:ring-2 focus-visible:ring-light-secondary focus:outline-none aria-invalid:border-light-error'

export function ProfessionalProfileEditor({
  profile,
  specialties,
  establishments,
  coverages,
  onSave,
}: ProfessionalProfileEditorProps) {
  const [form, setForm] = useState<FormState>(() => buildInitialState(profile))
  const [saving, setSaving] = useState(false)
  const [errorMessage, setErrorMessage] = useState('')
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<ProfessionalProfileField, string>>>({})
  const [saveSuccess, setSaveSuccess] = useState(false)
  const errorSummaryRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    setForm(buildInitialState(profile))
    setErrorMessage('')
    setFieldErrors({})
  }, [profile])

  useEffect(() => {
    if (errorMessage) errorSummaryRef.current?.focus()
  }, [errorMessage])

  const isDirty = useMemo(() => {
    const initial = buildInitialState(profile)
    const sameCoverages =
      form.coverageIds.length === initial.coverageIds.length &&
      form.coverageIds.every((id) => initial.coverageIds.includes(id))
    return (
      form.contact !== initial.contact ||
      form.specialtyId !== initial.specialtyId ||
      form.establishmentId !== initial.establishmentId ||
      form.acceptsPrivateCare !== initial.acceptsPrivateCare ||
      !sameCoverages
    )
  }, [form, profile])

  const selectedEstablishment = establishments.find((item) => item.id === form.establishmentId)

  const clearFeedback = () => {
    setSaveSuccess(false)
    setErrorMessage('')
  }

  const toggleCoverage = (coverageId: string) => {
    clearFeedback()
    setFieldErrors((prev) => ({ ...prev, modalities: undefined }))
    setForm((prev) => {
      const exists = prev.coverageIds.includes(coverageId)
      return {
        ...prev,
        coverageIds: exists
          ? prev.coverageIds.filter((id) => id !== coverageId)
          : [...prev.coverageIds, coverageId],
      }
    })
  }

  const handleReset = () => {
    setForm(buildInitialState(profile))
    setErrorMessage('')
    setFieldErrors({})
    setSaveSuccess(false)
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (saving) return

    setSaveSuccess(false)
    setErrorMessage('')

    const trimmedContact = form.contact.trim()
    const nextErrors: Partial<Record<ProfessionalProfileField, string>> = {}

    if (!trimmedContact || trimmedContact.length > 150) {
      nextErrors.contact = 'Ingresá un dato de contacto válido de hasta 150 caracteres.'
    }
    if (!form.specialtyId || !specialties.some((item) => item.id === form.specialtyId)) {
      nextErrors.specialtyId = 'Seleccioná una especialidad activa del catálogo.'
    }
    if (!form.establishmentId || !establishments.some((item) => item.id === form.establishmentId)) {
      nextErrors.establishmentId = 'Seleccioná un establecimiento activo del catálogo.'
    }
    if (!form.acceptsPrivateCare && form.coverageIds.length === 0) {
      nextErrors.modalities =
        'Seleccioná al menos una cobertura médica o habilitá la atención particular.'
    }

    if (Object.keys(nextErrors).length > 0) {
      setFieldErrors(nextErrors)
      setErrorMessage(
        nextErrors.modalities && Object.keys(nextErrors).length === 1
          ? nextErrors.modalities
          : 'Revisá los datos ingresados antes de guardar.',
      )
      return
    }

    setFieldErrors({})
    setSaving(true)
    try {
      await onSave({
        contact: trimmedContact,
        specialtyId: form.specialtyId,
        establishmentId: form.establishmentId,
        acceptsPrivateCare: form.acceptsPrivateCare,
        coverageIds: form.coverageIds,
      })
      setSaveSuccess(true)
    } catch (cause) {
      if (cause instanceof DOMException && cause.name === 'AbortError') return
      if (cause instanceof ProfessionalApiError) {
        setFieldErrors(cause.fields)
        setErrorMessage(cause.message)
      } else {
        setErrorMessage('No pudimos guardar los cambios. Intentá nuevamente.')
      }
    } finally {
      setSaving(false)
    }
  }

  return (
    <form onSubmit={handleSubmit} noValidate aria-busy={saving} className="flex flex-col gap-gutter-lg">
      {errorMessage && (
        <div
          ref={errorSummaryRef}
          tabIndex={-1}
          role="alert"
          className="rounded-lg border border-light-error bg-light-error-container text-light-on-error-container px-gutter-md py-3 flex items-start gap-2.5 text-body-md focus:outline-none"
        >
          <span className="material-symbols-outlined text-[20px] shrink-0 mt-0.5" aria-hidden="true">
            error
          </span>
          <span>{errorMessage}</span>
        </div>
      )}

      {saveSuccess && !isDirty && (
        <div
          role="status"
          className="rounded-lg bg-success-container text-on-success-container px-gutter-md py-3 flex items-center gap-2.5 text-body-md"
        >
          <span className="material-symbols-outlined text-[20px] shrink-0" aria-hidden="true">
            check_circle
          </span>
          <span>Perfil profesional actualizado correctamente.</span>
        </div>
      )}

      <fieldset disabled={saving} className="min-w-0">
        <div className="bg-light-surface-container-lowest rounded-lg border border-light-outline-variant shadow-sm divide-y divide-light-surface-container">
          {/* Bloque 1: Identidad (solo lectura) y contacto */}
          <section className="p-gutter-lg flex flex-col gap-gutter-md">
            <div>
              <h2 className="font-headline text-title-lg text-light-primary">
                Identidad y contacto profesional
              </h2>
              <p className="font-body text-body-sm text-light-on-surface-variant mt-0.5">
                Tu nombre y estado de publicación son de solo lectura. Actualizá el medio de contacto
                visible para tus pacientes.
              </p>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-md">
              <div className="flex flex-col gap-1.5">
                <span className="font-label text-label-md text-light-on-surface">
                  Nombre visible (solo lectura)
                </span>
                <p className="w-full rounded border border-light-outline-variant bg-light-surface-container-low px-3.5 py-2.5 text-body-md text-light-on-surface">
                  {profile.name}
                </p>
                {profile.registrationNumber && profile.jurisdiction && (
                  <p className="text-body-sm [overflow-wrap:anywhere]">Matrícula {profile.registrationNumber} · {profile.jurisdiction}</p>
                )}
              </div>

              <div className="flex flex-col gap-1.5">
                <label htmlFor="contact" className="font-label text-label-md text-light-on-surface">
                  Contacto profesional
                </label>
                <input
                  id="contact"
                  name="contact"
                  type="text"
                  maxLength={150}
                  required
                  value={form.contact}
                  aria-invalid={fieldErrors.contact ? true : undefined}
                  aria-describedby={fieldErrors.contact ? 'contact-error' : 'contact-hint'}
                  onChange={(e) => {
                    clearFeedback()
                    setFieldErrors((prev) => ({ ...prev, contact: undefined }))
                    setForm((prev) => ({ ...prev, contact: e.target.value }))
                  }}
                  placeholder="Ej. consultorio@ejemplo.test o teléfono"
                  className={inputClass}
                />
                {fieldErrors.contact ? (
                  <p id="contact-error" className="text-body-sm text-light-error">
                    {fieldErrors.contact}
                  </p>
                ) : (
                  <p id="contact-hint" className="text-body-sm text-light-on-surface-variant">
                    Correo electrónico o teléfono de contacto (máximo 150 caracteres).
                  </p>
                )}
              </div>
            </div>
          </section>

          {/* Bloque 2: Especialidad y establecimiento principal */}
          <section className="p-gutter-lg flex flex-col gap-gutter-md">
            <div>
              <h2 className="font-headline text-title-lg text-light-primary">
                Especialidad y establecimiento principal
              </h2>
              <p className="font-body text-body-sm text-light-on-surface-variant mt-0.5">
                Seleccioná una única especialidad y tu establecimiento principal dentro del catálogo
                habilitado.
              </p>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-gutter-md">
              <div className="flex flex-col gap-1.5">
                <label
                  htmlFor="specialtyId"
                  className="font-label text-label-md text-light-on-surface"
                >
                  Especialidad
                </label>
                <select
                  id="specialtyId"
                  name="specialtyId"
                  value={form.specialtyId}
                  aria-invalid={fieldErrors.specialtyId ? true : undefined}
                  aria-describedby={fieldErrors.specialtyId ? 'specialtyId-error' : undefined}
                  onChange={(e) => {
                    clearFeedback()
                    setFieldErrors((prev) => ({ ...prev, specialtyId: undefined }))
                    setForm((prev) => ({ ...prev, specialtyId: e.target.value }))
                  }}
                  className={inputClass}
                >
                  <option value="">Seleccioná una especialidad</option>
                  {specialties.map((specialty) => (
                    <option key={specialty.id} value={specialty.id}>
                      {specialty.name}
                    </option>
                  ))}
                </select>
                {fieldErrors.specialtyId && (
                  <p id="specialtyId-error" className="text-body-sm text-light-error">
                    {fieldErrors.specialtyId}
                  </p>
                )}
              </div>

              <div className="flex flex-col gap-1.5">
                <label
                  htmlFor="establishmentId"
                  className="font-label text-label-md text-light-on-surface"
                >
                  Establecimiento principal
                </label>
                <select
                  id="establishmentId"
                  name="establishmentId"
                  value={form.establishmentId}
                  aria-invalid={fieldErrors.establishmentId ? true : undefined}
                  aria-describedby={fieldErrors.establishmentId ? 'establishmentId-error' : undefined}
                  onChange={(e) => {
                    clearFeedback()
                    setFieldErrors((prev) => ({ ...prev, establishmentId: undefined }))
                    setForm((prev) => ({ ...prev, establishmentId: e.target.value }))
                  }}
                  className={inputClass}
                >
                  <option value="">Seleccioná un establecimiento</option>
                  {establishments.map((establishment) => (
                    <option key={establishment.id} value={establishment.id}>
                      {establishment.name} ({establishment.localityName})
                    </option>
                  ))}
                </select>
                {fieldErrors.establishmentId && (
                  <p id="establishmentId-error" className="text-body-sm text-light-error">
                    {fieldErrors.establishmentId}
                  </p>
                )}
              </div>
            </div>

            {selectedEstablishment && (
              <div className="rounded bg-light-surface-container-low p-gutter-md flex items-start gap-3">
                <span
                  className="w-9 h-9 rounded bg-soft-blue text-light-primary flex items-center justify-center shrink-0"
                  aria-hidden="true"
                >
                  <span className="material-symbols-outlined text-[20px]">local_hospital</span>
                </span>
                <div className="flex flex-col gap-0.5">
                  <span className="font-label text-label-lg text-light-primary">
                    {selectedEstablishment.name}
                  </span>
                  <span className="font-body text-body-sm text-light-on-surface-variant">
                    {selectedEstablishment.address} · {selectedEstablishment.localityName},{' '}
                    {selectedEstablishment.province}
                  </span>
                </div>
              </div>
            )}
          </section>

          {/* Bloque 3: Coberturas y atención particular */}
          <section className="p-gutter-lg flex flex-col gap-gutter-md">
            <div className="flex flex-col sm:flex-row sm:items-baseline justify-between gap-1">
              <div>
                <h2 className="font-headline text-title-lg text-light-primary">
                  Coberturas y atención particular
                </h2>
                <p className="font-body text-body-sm text-light-on-surface-variant mt-0.5">
                  Indicá al menos una cobertura activa o habilitá la consulta particular.
                </p>
              </div>
              <span className="font-label text-label-md text-light-secondary tabular-nums whitespace-nowrap">
                {form.coverageIds.length}{' '}
                {form.coverageIds.length === 1
                  ? 'cobertura seleccionada'
                  : 'coberturas seleccionadas'}
              </span>
            </div>

            <div
              role="group"
              aria-label="Coberturas médicas"
              aria-describedby={fieldErrors.modalities ? 'modalities-error' : undefined}
              className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-gutter-sm"
            >
              {coverages.map((coverage) => {
                const checked = form.coverageIds.includes(coverage.id)
                const checkboxId = `coverage-${coverage.id}`
                return (
                  <label
                    key={coverage.id}
                    htmlFor={checkboxId}
                    className={`flex items-center gap-2 px-3 py-2.5 rounded border cursor-pointer transition-colors duration-state-change select-none ${
                      checked
                        ? 'border-light-secondary bg-soft-mint text-on-soft-mint'
                        : 'border-light-outline-variant bg-light-surface-container-lowest text-light-on-surface hover:border-light-secondary'
                    }`}
                  >
                    <input
                      id={checkboxId}
                      type="checkbox"
                      checked={checked}
                      onChange={() => toggleCoverage(coverage.id)}
                      className="w-4 h-4 accent-light-secondary rounded cursor-pointer shrink-0"
                    />
                    <span className="font-label text-label-md truncate">{coverage.name}</span>
                  </label>
                )
              })}
            </div>

            <label
              htmlFor="acceptsPrivateCare"
              className="flex items-start gap-3 p-gutter-md rounded bg-soft-blue/60 border border-light-outline-variant cursor-pointer"
            >
              <input
                id="acceptsPrivateCare"
                name="acceptsPrivateCare"
                type="checkbox"
                checked={form.acceptsPrivateCare}
                onChange={(e) => {
                  clearFeedback()
                  setFieldErrors((prev) => ({ ...prev, modalities: undefined }))
                  setForm((prev) => ({ ...prev, acceptsPrivateCare: e.target.checked }))
                }}
                className="w-4 h-4 mt-0.5 accent-light-primary rounded cursor-pointer shrink-0"
              />
              <div className="flex flex-col gap-0.5">
                <span className="font-label text-label-lg text-light-primary">
                  Ofrezco atención particular
                </span>
                <span className="font-body text-body-sm text-light-on-surface-variant">
                  Se mostrará la etiqueta «Consulta particular» en tu ficha pública.
                </span>
              </div>
            </label>

            {fieldErrors.modalities && (
              <p id="modalities-error" className="text-body-sm text-light-error">
                {fieldErrors.modalities}
              </p>
            )}
          </section>

          {/* Barra de acciones */}
          <div className="p-gutter-lg bg-light-surface-container-low flex flex-col sm:flex-row sm:items-center justify-between gap-gutter-md">
            <div className="flex items-center gap-2 text-body-sm">
              {isDirty ? (
                <span className="inline-flex items-center gap-1.5 font-label text-label-md text-on-warning-container bg-warning-container px-3 py-1 rounded">
                  <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
                    edit_note
                  </span>
                  Tenés cambios sin guardar
                </span>
              ) : (
                <span className="font-body text-body-sm text-light-on-surface-variant">
                  Todos los cambios de tu perfil están guardados.
                </span>
              )}
            </div>

            <div className="flex flex-wrap items-center gap-gutter-sm">
              <button
                type="button"
                disabled={!isDirty || saving}
                onClick={handleReset}
                className="px-4 py-2.5 rounded border border-light-outline-variant bg-light-surface-container-lowest text-light-primary font-label text-label-lg hover:bg-soft-blue disabled:opacity-50 disabled:cursor-not-allowed transition-colors duration-state-change cursor-pointer whitespace-nowrap"
              >
                Descartar
              </button>
              <button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-2 px-5 py-2.5 rounded bg-light-primary text-light-on-primary font-label text-label-lg hover:bg-light-primary-container disabled:opacity-60 disabled:cursor-not-allowed transition-colors duration-state-change cursor-pointer whitespace-nowrap"
              >
                <span className="material-symbols-outlined text-[18px]" aria-hidden="true">
                  save
                </span>
                <span>{saving ? 'Guardando…' : 'Guardar cambios'}</span>
              </button>
            </div>
          </div>
        </div>
      </fieldset>
    </form>
  )
}
