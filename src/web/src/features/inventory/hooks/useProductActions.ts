import { useNavigate } from 'react-router'
import { useToast } from '@/design-system'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { useSession } from '@/features/session/session'
import { useSuggestions } from '@/features/suggestions/state/suggestionsContext'
import { ApiError } from '@/shared/api/client'
import type { InventoryItem } from '../domain/model'

/** Acciones de un producto del inventario. Las que la cuenta no puede hacer llegan como `null` y no se muestran. */
export function useProductActions(product: InventoryItem) {
  const { setProductActive } = useCatalog()
  const { can } = useSession()
  const { pendingByProduct } = useSuggestions()
  const { notify } = useToast()
  const navigate = useNavigate()
  const suggestionId = pendingByProduct.get(product.id)
  const go = (path: string) => () => {
    void navigate(path)
  }
  return {
    /** «Sin dato»: antes de recibir mercadería necesita su carga inicial. */
    load: product.stock === null && product.isActive && can('inventory.adjust') ? go('/ajustes?nuevo=carga_inicial') : null,
    receive: product.stock !== null && can('inventory.receive') ? go(`/entradas?producto=${product.id}`) : null,
    movements: go(`/movimientos?producto=${product.id}`),
    edit: can('catalog.manage') ? go(`/catalogo?editar=${product.id}`) : null,
    suggestion: suggestionId !== undefined
      ? { label: 'Ver sugerencia de compra', run: go(`/sugerencias?sugerencia=${suggestionId}`) }
      : can('suggestions.manage')
        ? { label: 'Solicitar sugerencia', run: go(`/sugerencias?solicitar=${product.id}`) }
        : null,
    deactivate: can('catalog.manage')
      ? () => {
          setProductActive(product, false).then(
            () => {
              notify({ title: 'Producto desactivado', description: `${product.name}. Puedes activarlo de nuevo desde Catálogo.` })
            },
            (reason: unknown) => {
              notify({ title: 'No se guardó el cambio', description: reason instanceof ApiError ? reason.message : undefined })
            },
          )
        }
      : null,
  }
}
