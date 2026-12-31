import type { InventoryItem, UnitOfMeasure } from '@/features/inventory/domain/model'
import { quantityError as baseQuantityError } from '@/features/inventory/domain/quantity'
import type { Page } from '@/shared/api/client'
import { toScaled } from '@/shared/lib/decimal'
import type { DecimalString } from '@/shared/lib/decimal'

export type Outcome = 'accepted' | 'modified' | 'rejected'
export type SuggestionStatus = 'pending' | Outcome

export const STATUS_LABEL: Record<SuggestionStatus, string> = { pending: 'Por evaluar', accepted: 'Aceptada', modified: 'Modificada', rejected: 'Rechazada' }

/** Valores del contrato para cada decisión. */
export const OUTCOME_CODE = { accepted: 'aceptada', modified: 'modificada', rejected: 'rechazada' } as const satisfies Record<Outcome, string>
type OutcomeCode = (typeof OUTCOME_CODE)[Outcome]

export interface SuggestionForecast {
  modelName: string
  modelVersion: string
  generatedAt: string
  periodStart: string
  periodEnd: string
  predictedQuantity: DecimalString
}

/** Sugerencia tal como la guarda el servidor (`GET /purchase-suggestions`). */
export interface SuggestionRecord {
  id: number
  requestId: number
  requestedAt: string
  requestedBy: string
  productId: number
  /** Existencia al solicitarla; `null` si el producto no tenía existencia registrada. */
  stockAtCalculation: DecimalString | null
  leadTimeDays: number | null
  suggestedQuantity: DecimalString | null
  /** Motivo por el que no hay cantidad: `sin_pronostico` o `regla_pendiente`. */
  unavailableReason: string | null
  /** Solo existe si un modelo generó el pronóstico; nunca se rellena con una estimación propia. */
  forecast: SuggestionForecast | null
  decision: { decision: OutcomeCode; finalQuantity: DecimalString | null; note: string | null; decidedBy: string; decidedAt: string } | null
}

/** Sugerencia con los datos vigentes de su producto. */
export type Suggestion = SuggestionRecord & { product: InventoryItem }

/** Lo mínimo de cada sugerencia sin decidir (`GET /purchase-suggestions/pending`). */
export interface PendingSuggestion {
  id: number
  productId: number
}

export const readPending = (json: unknown) => json as readonly PendingSuggestion[]
export const readSuggestion = (json: unknown) => json as SuggestionRecord
export const readSuggestions = (json: unknown) => json as Page<SuggestionRecord>

export function withProducts(records: readonly SuggestionRecord[], items: readonly InventoryItem[]): Suggestion[] {
  const byId = new Map(items.map((item) => [item.id, item]))
  return records.flatMap((record) => {
    const product = byId.get(record.productId)
    return product ? [{ ...record, product }] : []
  })
}

/** Sugerencia pendiente más reciente de cada producto. `pending` llega de la más reciente a la más antigua. */
export function latestByProduct(pending: readonly PendingSuggestion[]): Map<number, number> {
  return new Map(pending.toReversed().map((entry) => [entry.productId, entry.id]))
}

export function statusOf({ decision }: Pick<SuggestionRecord, 'decision'>): SuggestionStatus {
  if (!decision) return 'pending'
  return decision.decision === 'aceptada' ? 'accepted' : decision.decision === 'modificada' ? 'modified' : 'rejected'
}

/** Explica con palabras por qué el servidor no propuso una cantidad. */
export function reasonText(reason: string | null): string {
  if (reason === 'sin_pronostico') return 'Todavía no hay un pronóstico de demanda para este producto, así que el sistema no propone una cantidad.'
  if (reason === 'regla_pendiente') return 'Hay un pronóstico de demanda, pero aún no está definida la regla que lo convierte en una cantidad de compra.'
  return 'El sistema no propuso una cantidad.'
}

export function quantityError(value: string, unit: UnitOfMeasure, suggested: DecimalString | null): string | undefined {
  const problem = baseQuantityError(value, unit)
  if (problem) return problem
  return suggested !== null && toScaled(value, 3) === toScaled(suggested, 3) ? 'Es la misma cantidad sugerida. Cámbiala o elige «Aceptar».' : undefined
}
