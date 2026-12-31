const MIN = '2000-01-01'
const MAX = '2100-12-31'
export const DAY_LIMITS = { min: MIN, max: MAX } as const

const isDay = (value: string) => {
  const time = /^\d{4}-\d{2}-\d{2}$/.test(value) ? Date.parse(`${value}T00:00:00Z`) : NaN
  return !Number.isNaN(time) && new Date(time).toISOString().startsWith(value) && value >= MIN && value <= MAX
}

export interface DateRange {
  from: string
  to: string
  errors: { from?: string; to?: string }
  valid: boolean
}

/** Rango de días de Perú, ambos incluidos, tomado de la dirección. Son las mismas reglas del servidor. */
export function readDateRange(params: URLSearchParams): DateRange {
  const from = params.get('desde') ?? ''
  const to = params.get('hasta') ?? ''
  const errors: DateRange['errors'] = {}
  if (from && !isDay(from)) errors.from = 'Escribe una fecha válida.'
  if (to && !isDay(to)) errors.to = 'Escribe una fecha válida.'
  if (from && to && !errors.from && !errors.to && from > to) errors.to = 'Debe ser igual o posterior a la fecha inicial.'
  return { from, to, errors, valid: !errors.from && !errors.to }
}
