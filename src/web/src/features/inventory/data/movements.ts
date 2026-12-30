import type { Page } from '@/shared/api/client'
import type { DecimalString } from '@/shared/lib/decimal'

/** Contratos de `GET /stock-movements` y `GET /goods-receipts`. */
export interface StockMovement {
  id: number
  /** «recepcion», «carga_inicial» o «ajuste». */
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
  /** Solicitud que lo originó, su motivo y quién la presentó; `userName` es quien la autorizó. */
  stockAdjustmentId: number | null
  reason: string | null
  requestedBy: string | null
  /** Movimiento que este corrige y movimiento que lo corrigió. */
  correctsMovementId: number | null
  correctedByMovementId: number | null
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

/** Clase de movimiento: la entrada o el motivo de la solicitud. Son los valores del filtro `kind` de la API. */
export const movementKind = (movement: StockMovement) => movement.reason ?? movement.type
export const MOVEMENT_KIND_LABEL: Readonly<Record<string, string>> = {
  recepcion: 'Entrada de mercadería',
  carga_inicial: 'Carga inicial',
  diferencia_conteo: 'Diferencia de conteo',
  merma: 'Merma',
  deterioro: 'Deterioro',
  error_registro: 'Corrección de registro',
}
export const movementLabel = (movement: StockMovement) => MOVEMENT_KIND_LABEL[movementKind(movement)] ?? movement.type
