import { createContext, useContext } from 'react'
import type { InventoryCatalog, InventoryItem, Product, Supplier, UnitOfMeasure } from '@/features/inventory/domain/model'

export type ProductDraft = Omit<Product, 'id' | 'isActive' | 'version'>

/**
 * Catálogo y existencias leídos de la API. Las pantallas se montan cuando ya está cargado. Cada cambio se guarda primero
 * en el servidor; en pantalla solo se muestra lo que este confirmó. Los métodos lanzan `ApiError` si no se guardó.
 */
export interface CatalogApi {
  catalog: InventoryCatalog
  /** Todos los productos, también los inactivos. */
  items: readonly InventoryItem[]
  activeItems: readonly InventoryItem[]
  reload: () => void
  /** Crea (`product` nulo) o edita un producto. */
  saveProduct: (product: Product | null, draft: ProductDraft) => Promise<void>
  setProductActive: (product: { id: number; version: string }, active: boolean) => Promise<void>
  saveCategory: (id: number | null, name: string) => Promise<void>
  saveSupplier: (id: number | null, supplier: Omit<Supplier, 'id'>) => Promise<void>
  /** `isNew`: el código identifica a la unidad y no se puede cambiar después. */
  saveUnit: (unit: UnitOfMeasure, isNew: boolean) => Promise<void>
}

export const CatalogContext = createContext<CatalogApi | null>(null)

export function useCatalog(): CatalogApi {
  const api = useContext(CatalogContext)
  if (!api) throw new Error('useCatalog debe usarse dentro de <CatalogProvider>.')
  return api
}
