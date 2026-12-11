export type AttendanceStatus = 'Completed' | 'NoShow'
export type AppointmentStatus = 'Confirmed' | 'Cancelled' | AttendanceStatus

export const appointmentStatusLabel: Record<AppointmentStatus, string> = {
  Confirmed: 'Confirmado',
  Cancelled: 'Cancelado',
  Completed: 'Atendido',
  NoShow: 'Ausente',
}
