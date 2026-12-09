import type { ComponentType } from 'react'

export type AdminSection = { path: string; label: string; Page: ComponentType }

// Cada módulo registra su página junto con la funcionalidad que implementa.
const sections = import.meta.glob<AdminSection>('../*/adminSection.ts', {
  eager: true,
  import: 'default',
})

export const adminSections = Object.values(sections).sort((a, b) => a.path.localeCompare(b.path))
