import { expect, test } from 'vitest'
import type { StockMovement } from '@/features/inventory/data/movements'
import { UNIT_KG, UNIT_UND } from '@/features/inventory/domain/testing'
import { fromLimaInput, isCorrectable, quantityField, resultError, resultOf } from './model'
import type { Reason } from './model'

// Mismos ejemplos que la tabla del diseño y que las pruebas del servidor.
test.each<[Reason, string | null, string, string | null, string, string]>([
  ['carga_inicial', null, '12', null, '12', '12'],
  ['carga_inicial', null, '0', null, '0', '0'],
  ['diferencia_conteo', '20', '17', null, '17', '-3'],
  ['diferencia_conteo', '20', '23', null, '23', '3'],
  ['merma', '20', '4', null, '16', '-4'],
  ['deterioro', '10', '2.5', null, '7.5', '-2.5'],
  ['error_registro', '68', '5', '50', '23', '-45'],
  ['error_registro', '26', '1', '-10', '35', '9'],
  ['error_registro', '11', '0', '4', '7', '-4'],
])('%s con saldo %s y %s escrito', (reason, stock, written, original, balance, difference) => {
  expect(resultOf(reason, stock, written, original)).toEqual({ balance, difference })
})

test('sin saldo, sin original o sin cantidad no hay resultado', () => {
  expect(resultOf('merma', null, '1')).toBeNull()
  expect(resultOf('error_registro', '5', '1')).toBeNull()
  expect(resultOf('merma', '5', '')).toBeNull()
})

test('es exacto con las cantidades más grandes del esquema', () => {
  expect(resultOf('diferencia_conteo', '999999999999999.999', '999999999.001')).toEqual({ balance: '999999999.001', difference: '-999999000000000.998' })
})

test('avisa un saldo negativo, una corrección sin cambio y decimales no admitidos', () => {
  expect(resultError('merma', UNIT_UND, { balance: '-1', difference: '-6' })).toContain('debajo de cero')
  expect(resultError('error_registro', UNIT_UND, { balance: '5', difference: '0' })).toContain('ya está registrada')
  expect(resultError('diferencia_conteo', UNIT_UND, { balance: '5', difference: '0' })).toBeUndefined()
  expect(resultError('merma', UNIT_UND, { balance: '1.5', difference: '-1' })).toContain('decimales')
  expect(resultError('merma', UNIT_KG, { balance: '1.5', difference: '-1' })).toBeUndefined()
})

test('cada operación envía su propio campo', () => {
  expect((['carga_inicial', 'diferencia_conteo', 'merma', 'deterioro', 'error_registro'] as const).map((reason) => quantityField(reason).name)).toEqual([
    'countedQuantity', 'countedQuantity', 'lostQuantity', 'lostQuantity', 'correctQuantity',
  ])
})

test('no se corrigen conteos, correcciones ni movimientos ya corregidos', () => {
  const movement = (reason: string | null, correctedByMovementId: number | null = null) => ({ reason, correctedByMovementId }) as StockMovement
  expect([null, 'carga_inicial', 'merma', 'deterioro'].every((reason) => isCorrectable(movement(reason)))).toBe(true)
  expect([movement('diferencia_conteo'), movement('error_registro'), movement(null, 9)].some(isCorrectable)).toBe(false)
})

test('la hora escrita es la de Perú, sea cual sea la zona del equipo', () => {
  expect(fromLimaInput('2026-12-29T20:30')).toBe('2026-12-30T01:30:00.000Z')
  expect(fromLimaInput('')).toBeNull()
})
