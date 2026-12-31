import { useState } from 'react'
import { Button, Card, EmptyState, PageHeader, Select } from '@/design-system'
import { Plus, Truck, X } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { useSession } from '@/features/session/session'
import { ListPager } from '@/shared/api/ListPager'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { apiPath, useListParams } from '@/shared/hooks/useListParams'
import type { ListParams } from '@/shared/hooks/useListParams'
import { readDateRange } from '@/shared/lib/dateRange'
import { formatDateTime } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { DateRangeFields } from './components/DateRangeFields'
import { ReceiptDialog } from './components/ReceiptDialog'
import { readReceipts } from './data/movements'
import { withSymbol } from './domain/quantity'
import styles from './Records.module.css'

function Receipts({ path, list, filtered }: { path: string; list: ListParams; filtered: boolean }) {
  const query = useQuery(path, readReceipts)
  return (
    <QueryView query={query} label="Cargando entradas">
      {(data) =>
        data.total === 0 ? (
          filtered ? <EmptyState icon={<Truck size={20} />} title="Ninguna entrada coincide" description="Prueba con otras fechas o con otro proveedor." /> : <EmptyState icon={<Truck size={20} />} title="Todavía no hay entradas registradas" description="Un producto puede recibir entradas después de su carga inicial." />
        ) : (
          <>
            <ul role="list" className={styles.receipts}>
              {data.items.map((receipt) => (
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
            <ListPager label="Paginación de entradas" list={list} data={data} disabled={query.loading} />
          </>
        )
      }
    </QueryView>
  )
}

/** Mercadería recibida. `?producto=<id>` abre el registro con ese producto. */
export function ReceiptsScreen() {
  const { catalog, activeItems } = useCatalog()
  const { can } = useSession()
  const list = useListParams()
  const { params, page, pageSize, set } = list
  const [creating, setCreating] = useState(false)
  /** Cambia con cada entrada registrada para volver a leer la lista. */
  const [saved, setSaved] = useState(0)
  const supplier = catalog.suppliers.find((entry) => String(entry.id) === params.get('proveedor')) ?? null
  const range = readDateRange(params)
  const filtered = supplier !== null || range.from !== '' || range.to !== ''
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
        <div className={styles.filter}>
          <Select
            label="Proveedor"
            value={supplier ? String(supplier.id) : ''}
            onChange={(event) => {
              set({ proveedor: event.target.value })
            }}
          >
            <option value="">Todos</option>
            {catalog.suppliers.map((entry) => (
              <option key={entry.id} value={entry.id}>
                {entry.name}
              </option>
            ))}
          </Select>
          <DateRangeFields range={range} onChange={set} />
          {filtered ? (
            <Button
              size="sm"
              variant="ghost"
              className={styles.clear}
              icon={<X size={14} />}
              onClick={() => {
                set({ proveedor: null, desde: null, hasta: null })
              }}
            >
              Quitar filtros
            </Button>
          ) : null}
        </div>
        {range.valid ? (
          <Receipts key={saved} path={apiPath('/goods-receipts', { page, pageSize, supplierId: supplier?.id, from: range.from, to: range.to })} list={list} filtered={filtered} />
        ) : (
          <EmptyState title="Revisa las fechas" description="Corrige el campo marcado para ver las entradas." />
        )}
      </Card>
      {allowed && (creating || initial) ? (
        <ReceiptDialog
          key={initial?.id ?? 'new'}
          initial={initial}
          onClose={() => {
            setCreating(false)
            if (params.has('producto')) set({ producto: null })
          }}
          onSaved={() => {
            setSaved((current) => current + 1)
            set({ producto: null })
          }}
        />
      ) : null}
    </>
  )
}
