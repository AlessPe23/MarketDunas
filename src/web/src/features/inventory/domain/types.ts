/** Estado de existencias. `unknown`: sin existencia registrada, que es distinto de agotado. */
export type StockState = 'in-stock' | 'out' | 'unknown'

export const STOCK_STATE_ORDER: readonly StockState[] = ['in-stock', 'out', 'unknown']

export const STOCK_STATE_LABEL: Record<StockState, string> = {
  'in-stock': 'En stock',
  out: 'Agotado',
  unknown: 'Sin dato',
}

export type SortKey = 'name' | 'stock' | 'state' | 'price' | 'updatedAt'
export type SortDirection = 'asc' | 'desc'
