import type { ComponentType } from 'react'
import { AdminCatalogPage } from '../directory/admin/AdminCatalogPage'

type AdminSection = { path: string; label: string; Page: ComponentType }

export const adminSections: AdminSection[] = [
  { path: 'catalogos', label: 'Catálogos y establecimientos', Page: AdminCatalogPage },
]
