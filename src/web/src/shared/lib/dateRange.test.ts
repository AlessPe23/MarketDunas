import { expect, test } from 'vitest'
import { apiPath } from '@/shared/hooks/useListParams'
import { readDateRange } from './dateRange'

const read = (search: string) => readDateRange(new URLSearchParams(search))

test('acepta rangos abiertos, de un solo día y vacíos', () => {
  for (const search of ['', 'desde=2026-12-01', 'hasta=2026-12-01', 'desde=2026-12-01&hasta=2026-12-01']) expect(read(search).valid).toBe(true)
})

test('rechaza fechas inexistentes, fuera de rango o invertidas y dice en qué campo', () => {
  expect(read('desde=2026-02-30').errors).toHaveProperty('from')
  expect(read('hasta=0002-01-01').errors).toHaveProperty('to')
  expect(read('desde=2026-12-02&hasta=2026-12-01').errors).toEqual({ to: 'Debe ser igual o posterior a la fecha inicial.' })
})

test('la ruta de la API omite los filtros vacíos y codifica el texto', () => {
  expect(apiPath('/x', { page: 1, search: 'té & más', from: '', supplierId: null })).toBe('/x?page=1&search=t%C3%A9+%26+m%C3%A1s')
})
