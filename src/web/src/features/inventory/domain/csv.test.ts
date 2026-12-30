import { expect, it } from 'vitest'
import { toCsv } from './csv'
import { makeItem } from './testing'

it('escapa comillas, neutraliza fórmulas y conserva los decimales exactos', () => {
  const [, row] = toCsv([makeItem({ id: 1, name: '=SUMA(A1) "x"', stock: '-999999999999999.999', salePrice: null })]).split('\r\n')
  expect(row).toContain('"\'=SUMA(A1) ""x"""')
  expect(row).toContain(',-999999999999999.999,')
  expect(row?.endsWith(',')).toBe(true)
})
