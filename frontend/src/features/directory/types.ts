// Espejo de los DTOs del backend
export interface Locality {
  id: number
  name: string
  province: string
}

export interface CatalogItem {
  id: number
  name: string
}

export interface Establishment {
  id: number
  name: string
  address: string
  localityId: number
  localityName: string
  province: string
  phone: string
  email: string | null
}