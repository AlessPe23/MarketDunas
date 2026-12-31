import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import { Card, DataTable, EmptyState, MEDIA, PageHeader, Pager } from '@/design-system'
import { ArrowRight } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import type { InventoryItem } from '@/features/inventory/domain/model'
import { paginate, sortItems } from '@/features/inventory/domain/query'
import { classifyStock } from '@/features/inventory/domain/stock'
import { PAGE_SIZES } from '@/features/inventory/hooks/useInventoryView'
import { useSession } from '@/features/session/session'
import { useSuggestions } from '@/features/suggestions/state/suggestionsContext'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatDate } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import styles from './ReplenishmentScreen.module.css'

/** Lista de consulta: productos activos agotados. No registra entradas ni emite pedidos. */
export function ReplenishmentScreen() {
  const { activeItems } = useCatalog()
  const { pendingByProduct } = useSuggestions()
  const { can } = useSession()
  const compact = !useMediaQuery(MEDIA.compact)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[1])
  const rows = useMemo(() => sortItems(activeItems.filter((item) => classifyStock(item) === 'out'), 'updatedAt', 'desc'), [activeItems])
  const slice = paginate(rows, page, pageSize)

  const action = (item: InventoryItem) => {
    const suggestion = pendingByProduct.get(item.id)
    if (suggestion === undefined && !can('suggestions.manage')) return <span className={styles.muted}>Sin sugerencia</span>
    return (
      <Link to={suggestion !== undefined ? `/sugerencias?sugerencia=${suggestion}` : `/sugerencias?solicitar=${item.id}`} className={styles.link}>
        {suggestion !== undefined ? 'Ver sugerencia' : 'Solicitar sugerencia'}
        <ArrowRight size={14} aria-hidden="true" />
        <span className="sr-only"> de {item.name}</span>
      </Link>
    )
  }

  return (
    <>
      <PageHeader title="Reposición" description="Productos agotados, para saber qué falta en el anaquel." />
      <Card flush title={pluralize(rows.length, 'producto agotado', 'productos agotados')} description="Primero los que se agotaron más recientemente">
        {rows.length === 0 ? (
          <EmptyState title="No hay productos agotados" description="Aquí aparecen los productos cuya existencia registrada llegó a cero." />
        ) : (
          <>
            {compact ? (
              <ul role="list" className={styles.cards}>
                {slice.items.map((item) => (
                  <li key={item.id}>
                    <ProductImage product={item} />
                    <div>
                      <strong>{item.name}</strong>
                      <p className={styles.muted}>
                        {item.code} · {item.supplier?.name ?? 'Sin proveedor'}
                      </p>
                      <div className={styles.cardFoot}>{action(item)}</div>
                    </div>
                  </li>
                ))}
              </ul>
            ) : (
              <DataTable caption="Productos agotados" minWidth="44rem">
                <thead>
                  <tr>
                    <th scope="col">Producto</th>
                    <th scope="col">Proveedor</th>
                    <th scope="col">Último movimiento</th>
                    <th scope="col">Compra</th>
                  </tr>
                </thead>
                <tbody>
                  {slice.items.map((item) => (
                    <tr key={item.id}>
                      <td>
                        <span className={styles.product}>
                          <ProductImage product={item} />
                          <span>
                            <strong>{item.name}</strong>
                            <span className={styles.muted}>{item.code}</span>
                          </span>
                        </span>
                      </td>
                      <td>{item.supplier?.name ?? 'Sin proveedor'}</td>
                      <td>{item.updatedAt === null ? '—' : formatDate(item.updatedAt)}</td>
                      <td>{action(item)}</td>
                    </tr>
                  ))}
                </tbody>
              </DataTable>
            )}
            <Pager
              label="Paginación de productos agotados"
              pageSizes={PAGE_SIZES}
              page={slice.page}
              pageCount={slice.pageCount}
              from={slice.from}
              to={slice.to}
              total={slice.total}
              pageSize={pageSize}
              disabled={false}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size)
                setPage(1)
              }}
            />
          </>
        )}
      </Card>
    </>
  )
}
