import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button, PageHeader, Segmented } from '@/design-system'
import { FileSpreadsheet, Package, Plus, Scale, Tags, Truck } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { ProductFormDialog } from './components/ProductFormDialog'
import { ProductList } from './components/ProductList'
import { ReferenceDialog } from './components/ReferenceDialog'
import type { ReferenceTarget } from './components/ReferenceDialog'
import { ReferenceList } from './components/ReferenceList'
import type { ReferenceKind } from './components/ReferenceList'
import { useCatalog } from './state/catalogContext'
import styles from './components/CatalogLists.module.css'

type View = 'products' | ReferenceKind
const ADD_LABEL: Record<View, string> = { products: 'Registrar producto', category: 'Registrar categoría', supplier: 'Registrar proveedor', unit: 'Registrar unidad' }

/** Mantenimiento del catálogo. `?editar=<id>` abre la edición de un producto desde otras pantallas. */
export function CatalogScreen() {
  const { catalog } = useCatalog()
  const { can } = useSession()
  const [params, setParams] = useSearchParams()
  const [view, setView] = useState<View>('products')
  const [creating, setCreating] = useState(false)
  const [reference, setReference] = useState<ReferenceTarget | null>(null)
  const manage = can('catalog.manage')
  const editing = manage ? (catalog.products.find((product) => String(product.id) === params.get('editar')) ?? null) : null

  const close = () => {
    setCreating(false)
    setReference(null)
    if (params.has('editar')) setParams({}, { replace: true, preventScrollReset: true })
  }

  return (
    <>
      <PageHeader
        title="Catálogo de productos"
        description="Registra y mantén al día los productos, sus categorías, proveedores y unidades de medida."
        actions={
          <>
            {can('catalog.import') ? (
              <Link to="/catalogo/importar" className={styles.secondaryLink}>
                <FileSpreadsheet size={16} aria-hidden="true" />
                Importar desde Excel
              </Link>
            ) : null}
            {manage ? (
              <Button
                variant="primary"
                icon={<Plus size={16} />}
                onClick={() => {
                  if (view === 'products') setCreating(true)
                  else setReference({ kind: view, entry: null })
                }}
              >
                {ADD_LABEL[view]}
              </Button>
            ) : null}
          </>
        }
      />
      <div>
        <Segmented
          label="Sección del catálogo"
          value={view}
          onChange={setView}
          options={[
            { value: 'products', label: 'Productos', icon: <Package size={16} />, count: catalog.products.length },
            { value: 'category', label: 'Categorías', icon: <Tags size={16} />, count: catalog.categories.length },
            { value: 'supplier', label: 'Proveedores', icon: <Truck size={16} />, count: catalog.suppliers.length },
            { value: 'unit', label: 'Unidades', icon: <Scale size={16} />, count: catalog.units.length },
          ]}
        />
      </div>
      {view === 'products' ? (
        <ProductList
          onEdit={(id) => {
            setParams({ editar: String(id) }, { replace: true, preventScrollReset: true })
          }}
        />
      ) : (
        <ReferenceList key={view} kind={view} onEdit={setReference} />
      )}
      {editing || creating ? <ProductFormDialog key={editing?.id ?? 'new'} product={editing} onClose={close} /> : null}
      {reference ? <ReferenceDialog target={reference} onClose={close} /> : null}
    </>
  )
}
