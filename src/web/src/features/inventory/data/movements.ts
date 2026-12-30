import type { Page } from '@/shared/api/client'
import type { DecimalString } from '@/shared/lib/decimal'

/** Contratos de `GET /stock-movements` y `GET /goods-receipts`. */
export interface StockMovement {
  id: number
  /** Hoy solo existe «recepcion»; ventas y ajustes tendrán su propio tipo. */
  type: string
  productId: number
  productCode: string
  productName: string
  unitSymbol: string
  quantity: DecimalString
  balanceAfter: DecimalString
  occurredAt: string
  userName: string
  goodsReceiptId: number | null
  supplierName: string | null
  documentReference: string | null
}

export interface GoodsReceipt {
  id: number
  receivedAt: string
  supplierId: number | null
  supplierName: string | null
  documentReference: string | null
  userName: string
  lines: readonly { productId: number; productCode: string; productName: string; unitSymbol: string; quantity: DecimalString; balanceAfter: DecimalString }[]
}

export const readMovements = (json: unknown) => json as Page<StockMovement>
export const readReceipts = (json: unknown) => json as Page<GoodsReceipt>

export const MOVEMENT_LABEL: Readonly<Record<string, string>> = { recepcion: 'Entrada de mercadería' }
