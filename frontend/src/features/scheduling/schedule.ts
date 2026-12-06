export const schedulePath = '/profesional/horarios'
export const weekdays = ['Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado', 'Domingo']
export const scheduleZone = 'America/Argentina/Buenos_Aires'

export type Interval = { dayOfWeek: number; startTime: string; endTime: string }
export type Week = { timeZone: string; intervals: Interval[] }

export const timeFormatMessage = 'Completá ambos horarios en formato HH:mm.'

export function isWorkingTime(time: string) {
  return time.length === 5 && /^(?:[01][0-9]|2[0-3]):[0-5][0-9]$/.test(time)
}

function minutes(time: string) {
  if (!isWorkingTime(time)) return NaN
  return Number(time.slice(0, 2)) * 60 + Number(time.slice(3))
}

export function validate(intervals: Interval[]) {
  const errors: Record<number, string> = {}
  const byDay = new Map<number, { index: number; start: number; end: number }[]>()
  intervals.forEach((interval, index) => {
    const { dayOfWeek, startTime, endTime } = interval
    const start = minutes(startTime)
    const end = minutes(endTime)
    if (!Number.isInteger(dayOfWeek) || dayOfWeek < 1 || dayOfWeek > 7) {
      errors[index] = 'Seleccioná un día válido.'
    } else if (!Number.isFinite(start) || !Number.isFinite(end)) {
      errors[index] = timeFormatMessage
    } else if (start >= end) {
      errors[index] = 'El horario de cierre debe ser posterior al de inicio, en el mismo día.'
    } else {
      const day = byDay.get(dayOfWeek) ?? []
      day.push({ index, start, end })
      byDay.set(dayOfWeek, day)
    }
  })
  for (const day of byDay.values()) {
    day.sort((a, b) => a.start - b.start)
    let previous = day[0]
    for (const current of day.slice(1)) {
      if (current.start < previous.end) {
        errors[previous.index] = errors[current.index] = 'Las franjas del mismo día no pueden superponerse.'
      }
      if (current.end > previous.end) previous = current
    }
  }
  return errors
}

export function summarize(intervals: Interval[]) {
  return intervals.reduce((total, interval) => {
    const duration = minutes(interval.endTime) - minutes(interval.startTime)
    return { minutes: total.minutes + duration, slots: total.slots + Math.floor(duration / 30) }
  }, { minutes: 0, slots: 0 })
}

export function readWeek(value: unknown): Week {
  if (value && typeof value === 'object' && 'timeZone' in value && value.timeZone === scheduleZone &&
    'intervals' in value && Array.isArray(value.intervals)) {
    const intervals: Interval[] = []
    for (const row of value.intervals as unknown[]) {
      if (!row || typeof row !== 'object' || !('dayOfWeek' in row) || typeof row.dayOfWeek !== 'number' ||
        !('startTime' in row) || typeof row.startTime !== 'string' ||
        !('endTime' in row) || typeof row.endTime !== 'string') break
      intervals.push({ dayOfWeek: row.dayOfWeek, startTime: row.startTime, endTime: row.endTime })
    }
    if (intervals.length === value.intervals.length && Object.keys(validate(intervals)).length === 0) {
      return { timeZone: scheduleZone, intervals }
    }
  }
  throw new Error('El servidor devolvió un horario inválido. Intentá de nuevo.')
}
