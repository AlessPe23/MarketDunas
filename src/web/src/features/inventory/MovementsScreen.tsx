import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { Button, Card, DataTable, EmptyState, MEDIA, PageHeader, Pager } from '@/design-system'
import { History, X } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatDateTime } from '@/shared/lib/dates'
import { ProductPicker } from './components/ProductPicker'
import { MOVEMENT_LABEL, readMovements } from './data/movements'
import type { StockMovement } from './data/movements'
import { withSymbol } from './domain/quantity'
import { PAGE_SIZES } from './hooks/useInventoryView'
import styles from './Records.module.css'

const origin = (movement: StockMovement) => [movement.supplierName, movement.documentReference].filter(Boolean).join(' · ') || 'Sin indicar'

/** Historial de existencias: cada cambio con su cantidad, saldo, origen y responsable. `?producto=<id>` lo filtra. */
export function MovementsScreen() {
  const { items: products } = useCatalog()
  const compact = !useMediaQuery(MEDIA.compact)
  const [params, setParams] = useSearchParams()
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[1])
  const product = products.find((item) => String(item.id) === params.get('producto')) ?? null
  const query = useQuery(`/stock-movements?page=${page}&pageSize=${pageSize}${product ? `&productId=${product.id}` : ''}`, readMovements)
  const filter = (id: number | null) => {
    setPage(1)
    setParams(id === null ? {} : { producto: String(id) }, { replace: true })
  }

  return (
    <>
      <PageHeader title="Movimientos de inventario" description="Historial de todo lo que cambió las existencias, del más reciente al más antiguo." />
      <Card flush>
        <div className={styles.filter}>
          {product ? (
            <p className={styles.chip}>
              <span>
                Producto: <strong>{product.name}</strong>
              </span>
              <Button
                size="sm"
                variant="ghost"
                icon={<X size={14} />}
                onClick={() => {
                  filter(null)
                }}
              >
                Ver todos
              </Button>
            </p>
          ) : (
            <ProductPicker
              label="Filtrar por producto"
              action="Ver"
              items={products}
              onPick={(item) => {
                filter(item.id)
              }}
            />
          )}
        </div>
        <QueryView query={query} label="Cargando movimientos">
          {({ items, total }) =>
            total === 0 ? (
              <EmptyState
                icon={<History size={20} />}
                title={product ? 'Este producto no tiene movimientos' : 'Todavía no hay movimientos'}
                description="Cada entrada de mercadería que registres aparecerá aquí con la existencia resultante."
              />
            ) : (
              <>
                {compact ? (
                  <ul role="list" className={styles.cards}>
                    {items.map((movement) => (
                      <li key={movement.id}>
                        <span className={styles.main}>
                          <strong>{movement.productName}</strong>
                          <span className={styles.muted}>
                            {MOVEMENT_LABEL[movement.type] ?? movement.type} · {formatDateTime(movement.occurredAt)}
                          </span>
                          <span className={styles.muted}>
                            {origin(movement)} · {movement.userName}
                          </span>
                        </span>
                        <span className={styles.figures}>
                          <strong className="num">+{withSymbol(movement.quantity, movement.unitSymbol)}</strong>
                          <span className={styles.muted}>Quedaron {withSymbol(movement.balanceAfter, movement.unitSymbol)}</span>
                        </span>
                      </li>
                    ))}
                  </ul>
                ) : (
                  <DataTable caption="Movimientos de inventario" minWidth="58rem">
                    <thead>
                      <tr>
                        <th scope="col">Fecha</th>
                        <th scope="col">Producto</th>
                        <th scope="col">Movimiento</th>
                        <th scope="col" className="end">
                          Cantidad
                        </th>
                        <th scope="col" className="end">
                          Existencia resultante
                        </th>
                        <th scope="col">Origen</th>
                        <th scope="col">Responsable</th>
                      </tr>
                    </thead>
                    <tbody>
                      {items.map((movement) => (
                        <tr key={movement.id}>
                          <td className={styles.nowrap}>{formatDateTime(movement.occurredAt)}</td>
                          <td>
                            <span className={styles.main}>
                              <strong>{movement.productName}</strong>
                              <span className={styles.muted}>{movement.productCode}</span>
                            </span>
                          </td>
                          <td>{MOVEMENT_LABEL[movement.type] ?? movement.type}</td>
                          <td className="end num">
                            <strong>+{withSymbol(movement.quantity, movement.unitSymbol)}</strong>
                          </td>
                          <td className="end num">{withSymbol(movement.balanceAfter, movement.unitSymbol)}</td>
                          <td>{origin(movement)}</td>
                          <td>{movement.userName}</td>
                        </tr>
                      ))}
                    </tbody>
                  </DataTable>
                )}
                <Pager
                  label="Paginación de movimientos"
                  pageSizes={PAGE_SIZES}
                  page={page}
                  pageCount={Math.max(1, Math.ceil(total / pageSize))}
                  from={(page - 1) * pageSize + 1}
                  to={(page - 1) * pageSize + items.length}
                  total={total}
                  pageSize={pageSize}
                  disabled={query.loading}
                  onPageChange={setPage}
                  onPageSizeChange={(size) => {
                    setPageSize(size)
                    setPage(1)
                  }}
                />
              </>
            )
          }
        </QueryView>
      </Card>
    </>
  )
}
