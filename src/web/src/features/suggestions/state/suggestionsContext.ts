import { createContext, useContext } from 'react'
import type { Query } from '@/shared/api/useQuery'
import type { Outcome, PendingSuggestion } from '../domain/model'

export interface SuggestionsApi {
  /** Todas las sugerencias sin decisión, de la más reciente a la más antigua. El detalle se lee por páginas o una a una. */
  pending: readonly PendingSuggestion[]
  /** Sugerencia pendiente más reciente de cada producto. */
  pendingByProduct: ReadonlyMap<number, number>
  query: Query<readonly PendingSuggestion[]>
  /** Pide sugerencias para esos productos. Lanza `ApiError` si no se guardó. */
  request: (clientRequestId: string, productIds: readonly number[]) => Promise<void>
  /** Guarda la decisión. No emite órdenes de compra ni contacta al proveedor. */
  decide: (id: number, outcome: Outcome, finalQuantity: string | null, note: string | null) => Promise<void>
}

export const SuggestionsContext = createContext<SuggestionsApi | null>(null)

export function useSuggestions(): SuggestionsApi {
  const api = useContext(SuggestionsContext)
  if (!api) throw new Error('useSuggestions debe usarse dentro de <SuggestionsProvider>.')
  return api
}
