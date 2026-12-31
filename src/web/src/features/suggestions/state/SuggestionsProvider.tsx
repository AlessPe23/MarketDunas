import { useMemo } from 'react'
import type { ReactNode } from 'react'
import { api } from '@/shared/api/client'
import { useQuery } from '@/shared/api/useQuery'
import { OUTCOME_CODE, latestByProduct, readPending } from '../domain/model'
import { SuggestionsContext } from './suggestionsContext'
import type { SuggestionsApi } from './suggestionsContext'

/** Índice de sugerencias por evaluar, compartido por la navegación, el panel y las pantallas de compras. */
export function SuggestionsProvider({ children }: { children: ReactNode }) {
  const query = useQuery('/purchase-suggestions/pending', readPending)
  const value = useMemo<SuggestionsApi>(
    () => ({
      pending: query.data ?? [],
      pendingByProduct: latestByProduct(query.data ?? []),
      query,
      request: async (clientRequestId, productIds) => {
        await api.post('/purchase-suggestions/requests', { clientRequestId, productIds })
        query.reload()
      },
      decide: async (id, outcome, finalQuantity, note) => {
        await api.post(`/purchase-suggestions/${id}/decision`, { decision: OUTCOME_CODE[outcome], finalQuantity, note })
        query.update((pending) => pending.filter((entry) => entry.id !== id))
      },
    }),
    [query],
  )
  return <SuggestionsContext value={value}>{children}</SuggestionsContext>
}
