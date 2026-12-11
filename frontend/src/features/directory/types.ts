// Espejo de los DTOs del backend
export interface Locality {
  id: string
  name: string
  province: string
}

export interface CatalogItem {
  id: string
  name: string
}

export interface Establishment {
  id: string
  name: string
  address: string
  localityId: string
  localityName: string
  province: string
  phone: string
  email: string | null
  /** Guardia de 24 hs DECLARADA por el centro. */
  hasEmergency24h: boolean
  latitude?: number | null
  longitude?: number | null
}
