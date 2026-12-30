import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { Button, Card, EmptyState, PageHeader, Pager } from '@/design-system'
import { Plus, Truck } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { formatDateTime } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { ReceiptDialog } from './components/ReceiptDialog'
import { readReceipts } from './data/movements'
import { withSymbol } from './domain/quantity'
import { PAGE_SIZES } from './hooks/useInventoryView'
import styles from './Records.module.css'

/** Mercadería recibida. `?producto=<id>` abre el registro con ese producto. */
export function ReceiptsScreen() {
  const { activeItems } = useCatalog()
  const { can } = useSession()
  const [params, setParams] = useSearchParams()
  const [creating, setCreating] = useState(false)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[0])
  const query = useQuery(`/goods-receipts?page=${page}&pageSize=${pageSize}`, readReceipts)
  const allowed = can('inventory.receive')
  const initial = activeItems.find((item) => String(item.id) === params.get('producto')) ?? null
  const register = allowed ? (
    <Button
      variant="primary"
      icon={<Plus size={16} />}
      onClick={() => {
        setCreating(true)
      }}
    >
      Registrar entrada
    </Button>
  ) : null

  return (
    <>
      <PageHeader title="Entradas de mercadería" description="Lo que recibiste de tus proveedores. Cada entrada aumenta las existencias y queda en el historial." actions={register} />
      <Card flush>
        <QueryView query={query} label="Cargando entradas">
          {({ items, total }) =>
            total === 0 ? (
              <EmptyState icon={<Truck size={20} />} title="Todavía no hay entradas registradas" description="Al registrar la primera, los productos recibidos mostrarán su existencia en el inventario." />
            ) : (
              <>
                <ul role="list" className={styles.receipts}>
                  {items.map((receipt) => (
                    <li key={receipt.id}>
                      <details>
                        <summary>
                          <span className={styles.main}>
                            <strong>{receipt.supplierName ?? 'Proveedor sin indicar'}</strong>
                            <span className={styles.muted}>
                              {formatDateTime(receipt.receivedAt)} · {receipt.userName}
                              {receipt.documentReference ? ` · ${receipt.documentReference}` : null}
                            </span>
                          </span>
                          <span className="num">{pluralize(receipt.lines.length, 'producto', 'productos')}</span>
                        </summary>
                        <ul role="list" className={styles.lines}>
                          {receipt.lines.map((line) => (
                            <li key={line.productId}>
                              <span className={styles.main}>
                                {line.productName}
                                <span className={styles.muted}>{line.productCode}</span>
                              </span>
                              <span className={styles.figures}>
                                <strong className="num">+{withSymbol(line.quantity, line.unitSymbol)}</strong>
                                <span className={styles.muted}>Quedaron {withSymbol(line.balanceAfter, line.unitSymbol)}</span>
                              </span>
                            </li>
                          ))}
                        </ul>
                      </details>
                    </li>
                  ))}
                </ul>
                <Pager
                  label="Paginación de entradas"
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
      {allowed && (creating || initial) ? (
        <ReceiptDialog
          key={initial?.id ?? 'new'}
          initial={initial}
          onClose={() => {
            setCreating(false)
            if (params.has('producto')) setParams({}, { replace: true })
          }}
          onSaved={() => {
            setPage(1)
            query.reload()
          }}
        />
      ) : null}
    </>
  )
}
