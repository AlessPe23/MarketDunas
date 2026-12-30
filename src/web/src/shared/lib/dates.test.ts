import { expect, test } from 'vitest'
import { formatDate, formatDay, formatWhen } from './dates'

const now = new Date('2026-12-30T03:00:00Z') // 29 de diciembre, 10 p. m. en Perú

test('usa el día de Perú, no el de UTC', () => {
  expect(formatDate('2026-12-30T04:59:00Z')).toContain('29')
  expect(formatDate('2026-12-30T05:00:00Z')).toContain('30')
  expect(formatDay('2026-12-28')).toMatch(/^28 dic/i)
})

test('describe la cercanía según el día de Perú', () => {
  expect(formatWhen('2026-12-30T02:59:40Z', now)).toBe('Ahora')
  expect(formatWhen('2026-12-30T02:50:00Z', now)).toBe('Hace 10 min')
  expect(formatWhen('2026-12-29T06:00:00Z', now)).toMatch(/^Hoy, /)
  expect(formatWhen('2026-12-29T04:00:00Z', now)).toMatch(/^Ayer, /)
  expect(formatWhen('2026-12-27T04:00:00Z', now)).toContain('2026')
})
