import { NBSP, decimalPlaces, formatQuantity, isDecimalString, toScaled } from '@/shared/lib/decimal'
import type { DecimalString } from '@/shared/lib/decimal'
import type { UnitOfMeasure } from './model'
import { QUANTITY_SCALE } from './stock'

export const withSymbol = (quantity: DecimalString, symbol: string) => `${formatQuantity(quantity)}${NBSP}${symbol.replace(/ /g, NBSP)}`
export const withUnit = (quantity: DecimalString, unit: UnitOfMeasure) => withSymbol(quantity, unit.symbol)

/** Cambio de existencia con su signo: «+6 und», «−2.5 kg» o «0 und». */
export const signedWithSymbol = (quantity: DecimalString, symbol: string) => `${(toScaled(quantity, QUANTITY_SCALE) ?? 0n) > 0n ? '+' : ''}${withSymbol(quantity, symbol)}`

/** Mismas reglas que el servidor: hasta tres decimales y solo si la unidad los admite. Cero vale en conteos y correcciones. */
export function quantityError(value: string, unit: UnitOfMeasure, { allowZero = false } = {}): string | undefined {
  const text = value.trim()
  if (!text) return 'Escribe la cantidad.'
  if (!isDecimalString(text) || !/^\d{1,9}(\.\d+)?$/.test(text)) return 'Escribe una cantidad válida, solo con números.'
  if (!allowZero && (toScaled(text, QUANTITY_SCALE) ?? 0n) === 0n) return 'La cantidad debe ser mayor que cero.'
  if (/\.\d{4,}$/.test(text)) return 'Usa como máximo tres decimales.'
  return !unit.allowsFractions && decimalPlaces(text) > 0 ? `La unidad «${unit.name}» no admite decimales.` : undefined
}
