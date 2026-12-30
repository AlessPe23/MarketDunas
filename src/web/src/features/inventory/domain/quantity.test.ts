import { expect, test } from 'vitest'
import { quantityError, signedWithSymbol } from './quantity'
import { UNIT_KG, UNIT_UND } from './testing'

test.each(['', '0', '0.000', '-1', '+1', '1e3', 'abc', '1.0001', '1234567890', '.5', '1,5'])('rechaza «%s»', (value) => {
  expect(quantityError(value, UNIT_KG)).toBeTruthy()
})

test('un conteo puede ser cero, pero no negativo', () => {
  expect(quantityError('0', UNIT_UND, { allowZero: true })).toBeUndefined()
  expect(quantityError('-1', UNIT_UND, { allowZero: true })).toBeTruthy()
})

test('el cambio lleva su signo y cero no lleva ninguno', () => {
  expect(['6', '-2.5', '0', '0.000'].map((value) => signedWithSymbol(value, 'kg').replace(/\s/g, ' '))).toEqual(['+6 kg', '−2.5 kg', '0 kg', '0 kg'])
})

test('admite decimales solo si la unidad los permite', () => {
  expect(quantityError('2.125', UNIT_KG)).toBeUndefined()
  expect(quantityError('2.5', UNIT_UND)).toContain('decimales')
  expect(quantityError(' 24 ', UNIT_UND)).toBeUndefined()
  expect(quantityError('24.0', UNIT_UND)).toBeUndefined()
})
