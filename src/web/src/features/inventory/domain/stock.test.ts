import { expect, test } from 'vitest'
import { classifyStock } from './stock'

test('distingue agotado de sin existencia registrada', () => {
  expect(classifyStock({ stock: null })).toBe('unknown')
  expect(classifyStock({ stock: '0' })).toBe('out')
  expect(classifyStock({ stock: '0.000' })).toBe('out')
  expect(classifyStock({ stock: '0.001' })).toBe('in-stock')
  expect(classifyStock({ stock: '9'.repeat(15) })).toBe('in-stock')
})
