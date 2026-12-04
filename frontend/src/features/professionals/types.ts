export type PublicProfessionalProfile = {
  id: string
  fullName: string
  contact: string
  acceptsPrivateCare: boolean
  specialty: { id: string; name: string }
  establishment: {
    id: string
    name: string
    address: string
    contact: string
    location: { id: string; name: string }
    province: string
  }
  coverages: Array<{ id: string; name: string }>
}
