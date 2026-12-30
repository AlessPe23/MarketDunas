/** Las fechas llegan en UTC y siempre se muestran con la hora de Perú, sea cual sea la zona del equipo. */
const timeZone = 'America/Lima'
const dayKey = new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' })
const dateFormat = new Intl.DateTimeFormat('es-PE', { timeZone, day: '2-digit', month: 'short', year: 'numeric' })
const timeFormat = new Intl.DateTimeFormat('es-PE', { timeZone, hour: '2-digit', minute: '2-digit' })
const dayMonth = new Intl.DateTimeFormat('es-PE', { timeZone: 'UTC', day: 'numeric', month: 'short' })

/** «29 dic 2026» */
export const formatDate = (iso: string) => dateFormat.format(new Date(iso))

/** «29 dic 2026, 04:15 p. m.» */
export const formatDateTime = (iso: string) => `${formatDate(iso)}, ${timeFormat.format(new Date(iso))}`

/** Día sin hora («2026-12-28») como «28 dic». */
export const formatDay = (day: string) => dayMonth.format(new Date(`${day}T00:00:00Z`)).replace('.', '')

/** «Ahora», «Hace 5 min», «Hoy, 09:10 a. m.», «Ayer, …» o la fecha con la hora. */
export function formatWhen(iso: string, now: Date = new Date()): string {
  const at = new Date(iso)
  const minutes = Math.floor((now.getTime() - at.getTime()) / 60_000)
  if (minutes < 1) return 'Ahora'
  if (minutes < 60) return `Hace ${minutes} min`
  const days = Math.round((Date.parse(dayKey.format(now)) - Date.parse(dayKey.format(at))) / 86_400_000)
  return days > 1 ? formatDateTime(iso) : `${days === 0 ? 'Hoy' : 'Ayer'}, ${timeFormat.format(at)}`
}
