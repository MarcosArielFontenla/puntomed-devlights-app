/** comparten el aviso del listado, el de la ficha y las pruebas. */
export const EMERGENCY_DEMO_NOTICE =
  'Dato de demostración: la guardia de 24 hs la declara cada establecimiento y es ficticia. ' +
  'La disponibilidad de atención puede variar. Ante una urgencia médica, llamá al 107 (SAME).'

/** Insignia "Guardia 24 hs" para tarjetas y fichas.*/
export function EmergencyBadge() {
  return (
    <span className="inline-flex flex-col items-start gap-1">
      <span className="inline-flex items-center gap-1 px-2.5 py-0.5 rounded-full bg-soft-blue text-light-primary font-label text-label-md">
        <span className="material-symbols-outlined text-[16px]" aria-hidden="true">
          emergency
        </span>
        Guardia 24 hs
      </span>
      <span className="font-body text-body-sm text-light-on-surface-variant">declarada · dato de demo</span>
    </span>
  )
}

/** identifica la demo y aclara que la atención puede variar. */
export function EmergencyNotice() {
  return (
    <p
      role="note"
      className="font-body text-body-sm text-light-on-surface-variant flex items-start gap-1.5 rounded border border-light-outline-variant bg-light-surface-container-lowest px-3 py-2"
    >
      <span className="material-symbols-outlined text-[16px] shrink-0 mt-0.5" aria-hidden="true">
        info
      </span>
      <span>{EMERGENCY_DEMO_NOTICE}</span>
    </p>
  )
}
