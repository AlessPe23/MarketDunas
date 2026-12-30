import { useMemo } from 'react'
import type { ReactNode } from 'react'
import { readCatalog } from '@/features/inventory/data/dto'
import { assembleInventory } from '@/features/inventory/domain/assemble'
import type { Category, InventoryCatalog, Product, Supplier, UnitOfMeasure } from '@/features/inventory/domain/model'
import { api } from '@/shared/api/client'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import type { Query } from '@/shared/api/useQuery'
import { CatalogContext } from './catalogContext'
import type { CatalogApi } from './catalogContext'

function upsert<T>(entries: readonly T[], entry: T, key: (entry: T) => unknown): T[] {
  return entries.some((other) => key(other) === key(entry)) ? entries.map((other) => (key(other) === key(entry) ? entry : other)) : [...entries, entry]
}
const byId = (entry: { id: number }) => entry.id

function createApi(catalog: InventoryCatalog, { update, reload }: Pick<Query<InventoryCatalog>, 'update' | 'reload'>): CatalogApi {
  const items = assembleInventory(catalog)
  const applyProduct = (json: unknown) => {
    update((current) => ({ ...current, products: upsert(current.products, json as Product, byId) }))
  }
  return {
    catalog,
    items,
    activeItems: items.filter((item) => item.isActive),
    reload,
    saveProduct: async (product, draft) => {
      applyProduct(await (product ? api.put(`/products/${product.id}`, { ...draft, version: product.version }) : api.post('/products', draft)))
    },
    setProductActive: async ({ id, version }, active) => {
      applyProduct(await api.post(`/products/${id}/${active ? 'activate' : 'deactivate'}`, { version }))
    },
    saveCategory: async (id, name) => {
      const saved = (await (id === null ? api.post('/categories', { name }) : api.put(`/categories/${id}`, { name }))) as Category
      update((current) => ({ ...current, categories: upsert(current.categories, saved, byId) }))
    },
    saveSupplier: async (id, supplier) => {
      const saved = (await (id === null ? api.post('/suppliers', supplier) : api.put(`/suppliers/${id}`, supplier))) as Supplier
      update((current) => ({ ...current, suppliers: upsert(current.suppliers, saved, byId) }))
    },
    saveUnit: async ({ code, ...unit }, isNew) => {
      const saved = (await (isNew ? api.post('/units', { code, ...unit }) : api.put(`/units/${encodeURIComponent(code)}`, unit))) as UnitOfMeasure
      update((current) => ({ ...current, units: upsert(current.units, saved, (entry) => entry.code) }))
    },
  }
}

/** Carga el catálogo una vez por sesión y lo comparte. Mientras tanto muestra la carga o el error en lugar de las pantallas. */
export function CatalogProvider({ children }: { children: ReactNode }) {
  const query = useQuery('/inventory/catalog?includeInactive=true', readCatalog)
  const { data, update, reload } = query
  const catalogApi = useMemo(() => data && createApi(data, { update, reload }), [data, update, reload])
  return catalogApi ? (
    <CatalogContext value={catalogApi}>{children}</CatalogContext>
  ) : (
    <QueryView query={query} label="Cargando el catálogo" rows={8}>
      {() => null}
    </QueryView>
  )
}
