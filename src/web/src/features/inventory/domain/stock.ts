import { toScaled } from '@/shared/lib/decimal'
import type { InventoryItem } from './model'
import type { StockState } from './types'

/** Escala de las cantidades: DECIMAL(18,3). */
export const QUANTITY_SCALE = 3

/** No hay un estado de «stock bajo»: el minimarket todavía no define a partir de qué cantidad un producto está bajo. */
export function classifyStock(item: Pick<InventoryItem, 'stock'>): StockState {
  const stock = toScaled(item.stock, QUANTITY_SCALE)
  if (stock === null) return 'unknown'
  return stock === 0n ? 'out' : 'in-stock'
}
