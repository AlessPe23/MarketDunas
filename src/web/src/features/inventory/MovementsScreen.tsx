import { Link } from 'react-router'
import { Button, Card, DataTable, EmptyState, MEDIA, PageHeader, Select } from '@/design-system'
import { History, X } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { ListPager } from '@/shared/api/ListPager'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { apiPath, useListParams } from '@/shared/hooks/useListParams'
import type { ListParams } from '@/shared/hooks/useListParams'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { readDateRange } from '@/shared/lib/dateRange'
import { formatDateTime } from '@/shared/lib/dates'
import { DateRangeFields } from './components/DateRangeFields'
import { ProductPicker } from './components/ProductPicker'
import { MOVEMENT_KIND_LABEL, movementLabel, readMovements } from './data/movements'
import type { StockMovement } from './data/movements'
import { signedWithSymbol, withSymbol } from './domain/quantity'
import styles from './Records.module.css'

/** De dónde salió: la solicitud, el proveedor o el documento, y su relación con una corrección. */
function Origin({ movement }: { movement: StockMovement }) {
  const text = [movement.supplierName, movement.documentReference].filter(Boolean).join(' · ')
  return (
    <span className={styles.main}>
      {movement.stockAdjustmentId === null ? (
        <span>{text || 'Sin indicar'}</span>
      ) : (
        <Link to={`/ajustes/${movement.stockAdjustmentId}`} className={styles.link}>
          Solicitud {movement.stockAdjustmentId}
          {text ? ` · ${text}` : null}
        </Link>
      )}
      {movement.correctsMovementId === null ? null : <span className={styles.muted}>Corrige el movimiento {movement.correctsMovementId}</span>}
      {movement.correctedByMovementId === null ? null : <span className={styles.muted}>Corregido por el movimiento {movement.correctedByMovementId}</span>}
    </span>
  )
}

const responsible = (movement: StockMovement) => (movement.requestedBy === null ? movement.userName : `Solicitó ${movement.requestedBy}. Autorizó ${movement.userName}.`)

function Movements({ path, list, filtered, ofProduct }: { path: string; list: ListParams; filtered: boolean; ofProduct: boolean }) {
  const compact = !useMediaQuery(MEDIA.compact)
  const query = useQuery(path, readMovements)
  return (
    <QueryView query={query} label="Cargando movimientos">
      {(data) =>
        data.total === 0 ? (
          <EmptyState
            icon={<History size={20} />}
            title={filtered ? 'Ningún movimiento coincide' : ofProduct ? 'Este producto no tiene movimientos' : 'Todavía no hay movimientos'}
            description="Las entradas y los ajustes autorizados aparecerán aquí con la existencia resultante."
          />
        ) : (
          <>
            {compact ? (
              <ul role="list" className={styles.cards}>
                {data.items.map((movement) => (
                  <li key={movement.id}>
                    <span className={styles.main}>
                      <strong>{movement.productName}</strong>
                      <span className={styles.muted}>
                        {movementLabel(movement)} N.º {movement.id} · {formatDateTime(movement.occurredAt)}
                      </span>
                      <Origin movement={movement} />
                      <span className={styles.muted}>{responsible(movement)}</span>
                    </span>
                    <span className={styles.figures}>
                      <strong className="num">{signedWithSymbol(movement.quantity, movement.unitSymbol)}</strong>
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
                  {data.items.map((movement) => (
                    <tr key={movement.id}>
                      <td className={styles.nowrap}>{formatDateTime(movement.occurredAt)}</td>
                      <td>
                        <span className={styles.main}>
                          <strong>{movement.productName}</strong>
                          <span className={styles.muted}>{movement.productCode}</span>
                        </span>
                      </td>
                      <td>
                        <span className={styles.main}>
                          {movementLabel(movement)}
                          <span className={styles.muted}>N.º {movement.id}</span>
                        </span>
                      </td>
                      <td className="end num">
                        <strong>{signedWithSymbol(movement.quantity, movement.unitSymbol)}</strong>
                      </td>
                      <td className="end num">{withSymbol(movement.balanceAfter, movement.unitSymbol)}</td>
                      <td>
                        <Origin movement={movement} />
                      </td>
                      <td>{responsible(movement)}</td>
                    </tr>
                  ))}
                </tbody>
              </DataTable>
            )}
            <ListPager label="Paginación de movimientos" list={list} data={data} disabled={query.loading} />
          </>
        )
      }
    </QueryView>
  )
}

/** Historial de existencias: cada cambio con su cantidad, saldo, origen y responsable. Los filtros están en la dirección (`?producto=<id>`). */
export function MovementsScreen() {
  const { items: products } = useCatalog()
  const list = useListParams()
  const { params, page, pageSize, set } = list
  const product = products.find((item) => String(item.id) === params.get('producto')) ?? null
  const kind = Object.keys(MOVEMENT_KIND_LABEL).find((value) => value === params.get('clase')) ?? ''
  const range = readDateRange(params)
  const filter = (id: number | null) => {
    set({ producto: id === null ? null : String(id) })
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
          <Select
            label="Clase de movimiento"
            value={kind}
            onChange={(event) => {
              set({ clase: event.target.value })
            }}
          >
            <option value="">Todas</option>
            {Object.entries(MOVEMENT_KIND_LABEL).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </Select>
          <DateRangeFields range={range} onChange={set} />
          {kind || range.from || range.to ? (
            <Button
              size="sm"
              variant="ghost"
              className={styles.clear}
              icon={<X size={14} />}
              onClick={() => {
                set({ clase: null, desde: null, hasta: null })
              }}
            >
              Quitar filtros
            </Button>
          ) : null}
        </div>
        {range.valid ? (
          <Movements path={apiPath('/stock-movements', { page, pageSize, productId: product?.id, kind, from: range.from, to: range.to })} list={list} filtered={kind !== '' || range.from !== '' || range.to !== ''} ofProduct={product !== null} />
        ) : (
          <EmptyState title="Revisa las fechas" description="Corrige el campo marcado para ver los movimientos." />
        )}
      </Card>
    </>
  )
}
