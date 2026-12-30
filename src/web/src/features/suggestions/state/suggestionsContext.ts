import { createContext, useContext } from 'react'
import type { Query } from '@/shared/api/useQuery'
import type { Page } from '@/shared/api/client'
import type { Outcome, Suggestion, SuggestionRecord } from '../domain/model'

export interface SuggestionsApi {
  /** Sugerencias sin decisión, de la más reciente a la más antigua. */
  pending: readonly Suggestion[]
  /** Total en el servidor: puede superar a las que se cargaron. */
  pendingTotal: number
  query: Query<Page<SuggestionRecord>>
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
