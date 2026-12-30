import { NBSP, decimalPlaces, formatQuantity, isDecimalString, toScaled } from '@/shared/lib/decimal'
import type { DecimalString } from '@/shared/lib/decimal'
import type { UnitOfMeasure } from './model'
import { QUANTITY_SCALE } from './stock'

export const withSymbol = (quantity: DecimalString, symbol: string) => `${formatQuantity(quantity)}${NBSP}${symbol.replace(/ /g, NBSP)}`
export const withUnit = (quantity: DecimalString, unit: UnitOfMeasure) => withSymbol(quantity, unit.symbol)

/** Mismas reglas que el servidor: mayor que cero, hasta tres decimales y solo si la unidad los admite. */
export function quantityError(value: string, unit: UnitOfMeasure): string | undefined {
  const text = value.trim()
  if (!text) return 'Escribe la cantidad.'
  if (!isDecimalString(text) || !/^\d{1,9}(\.\d+)?$/.test(text)) return 'Escribe una cantidad válida, solo con números.'
  if ((toScaled(text, QUANTITY_SCALE) ?? 0n) === 0n) return 'La cantidad debe ser mayor que cero.'
  if (/\.\d{4,}$/.test(text)) return 'Usa como máximo tres decimales.'
  return !unit.allowsFractions && decimalPlaces(text) > 0 ? `La unidad «${unit.name}» no admite decimales.` : undefined
}
