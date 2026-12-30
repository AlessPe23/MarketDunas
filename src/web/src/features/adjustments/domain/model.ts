import type { UnitOfMeasure } from '@/features/inventory/domain/model'
import { QUANTITY_SCALE } from '@/features/inventory/domain/stock'
import type { StockMovement } from '@/features/inventory/data/movements'
import type { Page } from '@/shared/api/client'
import { decimalPlaces, fromScaled, toScaled } from '@/shared/lib/decimal'
import type { DecimalString } from '@/shared/lib/decimal'

/** Contratos de `/stock-adjustments`, `/stock-differences` y `/stock-reconciliation`. */
export type Reason = 'carga_inicial' | 'diferencia_conteo' | 'merma' | 'deterioro' | 'error_registro'
export type Status = 'borrador' | 'pendiente' | 'ejecutada' | 'rechazada' | 'descartada'

export interface AdjustmentSummary {
  id: number
  reason: Reason
  status: Status
  documentReference: string | null
  notes: string | null
  requestedById: number
  requestedBy: string
  createdAt: string
  requestedAt: string | null
  decidedBy: string | null
  decidedAt: string | null
  decisionNote: string | null
  executedAt: string | null
  lines: number
  differences: number
}

export interface AdjustmentLine {
  productId: number
  productCode: string
  productName: string
  unitSymbol: string
  /** Saldo del sistema al anotar; `null` si el producto estaba «Sin dato». */
  registeredQuantity: DecimalString | null
  /** Saldo que quedaría, nunca la cantidad perdida. */
  correctedQuantity: DecimalString
  difference: DecimalString
  /** Saldo actual; solo mientras la solicitud está abierta. */
  currentQuantity: DecimalString | null
  observedAt: string
  recordedAt: string
  correction: { movementId: number; type: string; reason: string | null; occurredAt: string; recordedQuantity: DecimalString; correctQuantity: DecimalString } | null
  movement: { id: number; quantity: DecimalString; balanceBefore: DecimalString; balanceAfter: DecimalString } | null
  /** Por qué no se puede aplicar ahora. */
  problem: string | null
}

export interface AdjustmentDetail {
  request: AdjustmentSummary
  version: string
  lines: readonly AdjustmentLine[]
}

export interface StockDifference {
  adjustmentId: number
  reason: Reason
  status: Status
  productId: number
  productCode: string
  productName: string
  unitSymbol: string
  registeredQuantity: DecimalString
  correctedQuantity: DecimalString
  difference: DecimalString
  observedAt: string
  requestedBy: string
  decidedBy: string | null
}

export interface Reconciliation {
  products: number
  mismatches: readonly { productId: number; productCode: string; productName: string; balance: DecimalString | null; movementsTotal: DecimalString | null; lastBalance: DecimalString | null }[]
}

export const readAdjustments = (json: unknown) => json as Page<AdjustmentSummary>
export const readAdjustment = (json: unknown) => json as AdjustmentDetail
export const readDifferences = (json: unknown) => json as Page<StockDifference>
export const readReconciliation = (json: unknown) => json as Reconciliation

export const REASON_LABEL: Readonly<Record<Reason, string>> = {
  carga_inicial: 'Carga inicial',
  diferencia_conteo: 'Diferencia de conteo',
  merma: 'Merma',
  deterioro: 'Deterioro',
  error_registro: 'Error de registro',
}
export const REASON_HELP: Readonly<Record<Reason, string>> = {
  carga_inicial: 'Primer conteo de productos «Sin dato».',
  diferencia_conteo: 'Contaste y el saldo no coincide, o quieres confirmarlo.',
  merma: 'Mercadería perdida, con la causa comprobada.',
  deterioro: 'Mercadería dañada o vencida que ya no se puede vender.',
  error_registro: 'Un movimiento se anotó con una cantidad equivocada.',
}
export const REASONS = Object.keys(REASON_LABEL) as readonly Reason[]
/** Motivos que cambian una existencia ya registrada: se consultan por separado y nunca se suman como pérdidas. */
export const DIFFERENCE_REASONS = REASONS.filter((reason) => reason !== 'carga_inicial')

export const STATUS_LABEL: Readonly<Record<Status, string>> = { borrador: 'Borrador', pendiente: 'Por autorizar', ejecutada: 'Aplicada', rechazada: 'Rechazada', descartada: 'Descartada' }
export const STATUSES = Object.keys(STATUS_LABEL) as readonly Status[]

export const isLoss = (reason: Reason) => reason === 'merma' || reason === 'deterioro'
export const isCount = (reason: Reason) => reason === 'carga_inicial' || reason === 'diferencia_conteo'
export const requestName = (id: number) => `Solicitud ${id}`

/** Lo que escribe el encargado según el motivo. Cada uno viaja en su propio campo para no confundirlos. */
export function quantityField(reason: Reason) {
  if (isCount(reason)) return { name: 'countedQuantity', label: 'Cantidad contada' } as const
  if (isLoss(reason)) return { name: 'lostQuantity', label: 'Cantidad perdida' } as const
  return { name: 'correctQuantity', label: 'Cantidad correcta' } as const
}

export interface Result {
  balance: DecimalString
  difference: DecimalString
}

/** Saldo que quedaría y lo que se suma. `null` si falta un dato. El servidor repite el cálculo con el saldo vigente. */
export function resultOf(reason: Reason, stock: DecimalString | null, written: DecimalString, original: DecimalString | null = null): Result | null {
  const amount = toScaled(written, QUANTITY_SCALE)
  const current = reason === 'carga_inicial' ? 0n : toScaled(stock, QUANTITY_SCALE)
  if (amount === null || current === null) return null
  let balance = amount
  if (isLoss(reason)) balance = current - amount
  if (reason === 'error_registro') {
    const recorded = toScaled(original, QUANTITY_SCALE)
    if (recorded === null) return null
    // Se escribe sin signo: el sentido es el del movimiento original.
    balance = current + (recorded < 0n ? -amount : amount) - recorded
  }
  return { balance: fromScaled(balance, QUANTITY_SCALE), difference: fromScaled(balance - current, QUANTITY_SCALE) }
}

/** Por qué no se puede anotar ese resultado, con las mismas reglas que el servidor. */
export function resultError(reason: Reason, unit: UnitOfMeasure, result: Result): string | undefined {
  if (result.balance.startsWith('-')) return 'La existencia quedaría por debajo de cero.'
  if (reason === 'error_registro' && result.difference === '0') return 'Es la cantidad que ya está registrada.'
  return !unit.allowsFractions && decimalPlaces(result.balance) > 0 ? `La unidad «${unit.name}» no admite decimales.` : undefined
}

/** Entradas, cargas iniciales, mermas y deterioros se corrigen una vez. Un conteo o una corrección se resuelve contando. */
export const isCorrectable = (movement: StockMovement) =>
  movement.correctedByMovementId === null && movement.reason !== 'diferencia_conteo' && movement.reason !== 'error_registro'

/** El control de fecha no lleva zona: se interpreta como hora de Perú, igual que se muestra en toda la aplicación. */
export const fromLimaInput = (value: string) => (value ? new Date(`${value}:00-05:00`).toISOString() : null)
