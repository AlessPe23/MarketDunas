import { useMemo, useState } from 'react'
import { Card, DataTable, EmptyState, MEDIA, Pager } from '@/design-system'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { withUnit } from '@/features/inventory/domain/quantity'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatDateTime } from '@/shared/lib/dates'
import { readSuggestions, statusOf, withProducts } from '../domain/model'
import type { Suggestion } from '../domain/model'
import { StatusBadge } from './StatusBadge'
import styles from './DecisionHistory.module.css'

const PAGE_SIZES = [10, 25, 50] as const
const suggested = (entry: Suggestion) => (entry.suggestedQuantity === null ? 'Sin cantidad' : withUnit(entry.suggestedQuantity, entry.product.unit))
const final = (entry: Suggestion) => (entry.decision?.finalQuantity == null ? 'No se compra' : withUnit(entry.decision.finalQuantity, entry.product.unit))

/** Decisiones guardadas en el servidor, de la más reciente a la más antigua. */
export function DecisionHistory() {
  const { items } = useCatalog()
  const compact = !useMediaQuery(MEDIA.compact)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[0])
  const query = useQuery(`/purchase-suggestions?decided=true&page=${page}&pageSize=${pageSize}`, readSuggestions)
  const rows = useMemo(() => withProducts(query.data?.items ?? [], items), [query.data, items])
  return (
    <Card flush title="Decisiones anteriores" description="De la más reciente a la más antigua">
      <QueryView query={query} label="Cargando decisiones">
        {({ total }) =>
          total === 0 ? (
            <EmptyState title="Todavía no hay decisiones" description="Aparecerán aquí cuando evalúes una sugerencia." />
          ) : (
            <>
              {compact ? (
                <ul role="list" className={styles.cards}>
                  {rows.map((entry) => (
                    <li key={entry.id}>
                      <div className={styles.cardTop}>
                        <strong>{entry.product.name}</strong>
                        <StatusBadge status={statusOf(entry)} />
                      </div>
                      <p className="num">
                        Sugerido: {suggested(entry)} · Decidido: {final(entry)}
                      </p>
                      {entry.decision?.note ? <p>{entry.decision.note}</p> : null}
                      <p className={styles.muted}>
                        {entry.decision?.decidedBy} · {entry.decision ? formatDateTime(entry.decision.decidedAt) : null}
                      </p>
                    </li>
                  ))}
                </ul>
              ) : (
                <DataTable caption="Decisiones anteriores" minWidth="58rem">
                  <thead>
                    <tr>
                      <th scope="col">Producto</th>
                      <th scope="col">Decisión</th>
                      <th scope="col" className="end">
                        Sugerido
                      </th>
                      <th scope="col" className="end">
                        Decidido
                      </th>
                      <th scope="col">Comentario</th>
                      <th scope="col">Responsable</th>
                      <th scope="col">Fecha</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((entry) => (
                      <tr key={entry.id}>
                        <td>
                          <div className={styles.product}>
                            <ProductImage product={entry.product} />
                            <div>
                              <strong>{entry.product.name}</strong>
                              <span>{entry.product.code}</span>
                            </div>
                          </div>
                        </td>
                        <td>
                          <StatusBadge status={statusOf(entry)} />
                        </td>
                        <td className="end num">{suggested(entry)}</td>
                        <td className="end num">
                          <strong>{final(entry)}</strong>
                        </td>
                        <td className={styles.note}>{entry.decision?.note ?? <span className={styles.muted}>Sin comentario</span>}</td>
                        <td>{entry.decision?.decidedBy}</td>
                        <td className={styles.nowrap}>{entry.decision ? formatDateTime(entry.decision.decidedAt) : null}</td>
                      </tr>
                    ))}
                  </tbody>
                </DataTable>
              )}
              <Pager
                label="Paginación de decisiones"
                pageSizes={PAGE_SIZES}
                page={page}
                pageCount={Math.max(1, Math.ceil(total / pageSize))}
                from={(page - 1) * pageSize + 1}
                to={(page - 1) * pageSize + (query.data?.items.length ?? 0)}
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
  )
}
