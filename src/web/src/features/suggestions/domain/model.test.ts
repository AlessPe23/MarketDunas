import { expect, test } from 'vitest'
import { UNIT_UND, makeItem } from '@/features/inventory/domain/testing'
import { latestByProduct, quantityError, reasonText, statusOf, withProducts } from './model'
import type { SuggestionRecord } from './model'

const record: SuggestionRecord = { id: 1, requestId: 1, requestedAt: '2026-12-29T15:00:00Z', requestedBy: 'Prueba', productId: 7, stockAtCalculation: null, leadTimeDays: null, suggestedQuantity: null, unavailableReason: 'sin_pronostico', forecast: null, decision: null }

test('une cada sugerencia con su producto del catálogo', () => {
  expect(withProducts([record, { ...record, id: 2, productId: 99 }], [makeItem({ id: 7, name: 'Arroz' })])).toMatchObject([{ id: 1, product: { name: 'Arroz' } }])
})

test('de un producto con varias pendientes usa la más reciente', () => {
  expect([...latestByProduct([{ id: 9, productId: 1 }, { id: 5, productId: 2 }, { id: 3, productId: 1 }])].sort()).toEqual([[1, 9], [2, 5]])
})

test('el estado sale de la decisión guardada', () => {
  const decision = { finalQuantity: '3', note: null, decidedBy: 'Prueba', decidedAt: '2026-12-29T15:00:00Z' }
  expect(statusOf(record)).toBe('pending')
  expect(statusOf({ decision: { ...decision, decision: 'aceptada' } })).toBe('accepted')
  expect(statusOf({ decision: { ...decision, decision: 'modificada' } })).toBe('modified')
  expect(statusOf({ decision: { ...decision, decision: 'rechazada', finalQuantity: null } })).toBe('rejected')
})

test('explica siempre por qué no hay cantidad', () => {
  expect(reasonText('sin_pronostico')).toContain('pronóstico')
  expect(reasonText('regla_pendiente')).toContain('regla')
  expect(reasonText('otro')).toBeTruthy()
})

test('al modificar exige una cantidad distinta de la sugerida', () => {
  expect(quantityError('12.0', UNIT_UND, '12')).toContain('misma')
  expect(quantityError('12', UNIT_UND, null)).toBeUndefined()
})
