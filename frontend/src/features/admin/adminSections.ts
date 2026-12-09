import type { ComponentType } from 'react'
import { AdminPublicationPage } from '../professionals/pages/AdminPublicationPage'

type AdminSection = { path: string; label: string; Page: ComponentType }

export const adminSections: AdminSection[] = [
  { path: 'profesionales', label: 'Profesionales', Page: AdminPublicationPage },
]
