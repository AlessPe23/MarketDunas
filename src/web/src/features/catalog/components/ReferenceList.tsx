import { useState } from 'react'
import { Badge, Card, EmptyState, IconButton, SearchInput } from '@/design-system'
import { Pencil, Scale, Tags, Truck } from '@/design-system/icons'
import type { InventoryCatalog } from '@/features/inventory/domain/model'
import { useSession } from '@/features/session/session'
import { pluralize } from '@/shared/lib/plural'
import { normalizeText } from '@/shared/lib/text'
import { useCatalog } from '../state/catalogContext'
import type { ReferenceTarget } from './ReferenceDialog'
import styles from './CatalogLists.module.css'

export type ReferenceKind = ReferenceTarget['kind']

const TEXT = {
  category: { icon: Tags, search: 'Buscar categorías', one: 'categoría', other: 'categorías' },
  supplier: { icon: Truck, search: 'Buscar proveedores', one: 'proveedor', other: 'proveedores' },
  unit: { icon: Scale, search: 'Buscar unidades', one: 'unidad', other: 'unidades' },
} as const

interface Row {
  key: string | number
  name: string
  detail: string | null
  inactive: boolean
  products: number
  target: ReferenceTarget
}

function rowsOf(kind: ReferenceKind, catalog: InventoryCatalog): Row[] {
  const count = (matches: (product: InventoryCatalog['products'][number]) => boolean) => catalog.products.filter(matches).length
  if (kind === 'category') {
    return catalog.categories.map((entry) => ({ key: entry.id, name: entry.name, detail: null, inactive: false, products: count((product) => product.categoryId === entry.id), target: { kind, entry } }))
  }
  if (kind === 'supplier') {
    return catalog.suppliers.map((entry) => ({
      key: entry.id,
      name: entry.name,
      detail: entry.leadTimeDays === null ? 'Plazo de entrega sin indicar' : `Entrega en ${pluralize(entry.leadTimeDays, 'día', 'días')}`,
      inactive: !entry.isActive,
      products: count((product) => product.supplierId === entry.id),
      target: { kind, entry },
    }))
  }
  return catalog.units.map((entry) => ({
    key: entry.code,
    name: `${entry.name} (${entry.symbol})`,
    detail: entry.allowsFractions ? 'Admite decimales' : 'Solo cantidades enteras',
    inactive: false,
    products: count((product) => product.unitCode === entry.code),
    target: { kind, entry },
  }))
}

/** Categorías, proveedores o unidades en tarjetas, con el número de productos que los usan. */
export function ReferenceList({ kind, onEdit }: { kind: ReferenceKind; onEdit: (target: ReferenceTarget) => void }) {
  const { catalog } = useCatalog()
  const { can } = useSession()
  const [query, setQuery] = useState('')
  const text = TEXT[kind]
  const Icon = text.icon
  const all = rowsOf(kind, catalog)
  const rows = all.filter((row) => normalizeText(row.name).includes(normalizeText(query))).sort((a, b) => a.name.localeCompare(b.name, 'es'))

  return (
    <Card flush>
      <div className={styles.toolbar}>
        <SearchInput
          className={styles.search}
          label={text.search}
          placeholder={text.search}
          value={query}
          onChange={(event) => {
            setQuery(event.target.value)
          }}
        />
        <p className={styles.results} role="status">
          {pluralize(rows.length, text.one, text.other)}
        </p>
      </div>
      {rows.length === 0 ? (
        all.length === 0 ? (
          <EmptyState icon={<Icon size={20} />} title={`Todavía no hay ${text.other}`} description="Lo que registres aparecerá aquí y podrás asignarlo a los productos." />
        ) : (
          <EmptyState title="Sin coincidencias" description="Prueba con otro nombre." />
        )
      ) : (
        <ul role="list" className={styles.cards}>
          {rows.map((row) => (
            <li key={row.key} className={styles.entry}>
              <span className={styles.entryIcon} aria-hidden="true">
                <Icon size={18} />
              </span>
              <span className={styles.entryText}>
                <span className={styles.entryName}>{row.name}</span>
                <span className={styles.code}>
                  {pluralize(row.products, 'producto', 'productos')}
                  {row.detail ? ` · ${row.detail}` : null}
                </span>
                {row.inactive ? <Badge>Inactivo</Badge> : null}
              </span>
              {can('catalog.manage') ? (
                <IconButton
                  label={`Editar ${row.name}`}
                  icon={<Pencil size={16} />}
                  onClick={() => {
                    onEdit(row.target)
                  }}
                />
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
