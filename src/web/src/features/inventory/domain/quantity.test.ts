import { expect, test } from 'vitest'
import { quantityError } from './quantity'
import { UNIT_KG, UNIT_UND } from './testing'

test.each(['', '0', '0.000', '-1', '+1', '1e3', 'abc', '1.0001', '1234567890', '.5', '1,5'])('rechaza «%s»', (value) => {
  expect(quantityError(value, UNIT_KG)).toBeTruthy()
})

test('admite decimales solo si la unidad los permite', () => {
  expect(quantityError('2.125', UNIT_KG)).toBeUndefined()
  expect(quantityError('2.5', UNIT_UND)).toContain('decimales')
  expect(quantityError(' 24 ', UNIT_UND)).toBeUndefined()
  expect(quantityError('24.0', UNIT_UND)).toBeUndefined()
})
