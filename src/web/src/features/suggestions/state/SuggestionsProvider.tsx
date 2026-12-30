import { useMemo } from 'react'
import type { ReactNode } from 'react'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { api } from '@/shared/api/client'
import { useQuery } from '@/shared/api/useQuery'
import { OUTCOME_CODE, readSuggestions, withProducts } from '../domain/model'
import { SuggestionsContext } from './suggestionsContext'
import type { SuggestionsApi } from './suggestionsContext'

/** Sugerencias por evaluar, compartidas por la navegación, el panel y las pantallas de compras. */
export function SuggestionsProvider({ children }: { children: ReactNode }) {
  const { items } = useCatalog()
  const query = useQuery('/purchase-suggestions?decided=false&pageSize=200', readSuggestions)
  const value = useMemo<SuggestionsApi>(
    () => ({
      pending: withProducts(query.data?.items ?? [], items),
      pendingTotal: query.data?.total ?? 0,
      query,
      request: async (clientRequestId, productIds) => {
        await api.post('/purchase-suggestions/requests', { clientRequestId, productIds })
        query.reload()
      },
      decide: async (id, outcome, finalQuantity, note) => {
        await api.post(`/purchase-suggestions/${id}/decision`, { decision: OUTCOME_CODE[outcome], finalQuantity, note })
        query.update((page) => ({ ...page, items: page.items.filter((entry) => entry.id !== id), total: page.total - 1 }))
      },
    }),
    [items, query],
  )
  return <SuggestionsContext value={value}>{children}</SuggestionsContext>
}
