export type PublicProfessionalProfile = {
  id: string
  name: string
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

export type MyProfessionalProfile = PublicProfessionalProfile & {
  isPublished: boolean
}

export type UpdateMyProfessionalProfileRequest = {
  contact: string
  specialtyId: string
  establishmentId: string
  acceptsPrivateCare: boolean
  coverageIds: string[]
}
