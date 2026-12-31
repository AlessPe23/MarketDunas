import { Button, Card, EmptyState, PageHeader, Select } from '@/design-system'
import { History, X } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { DateRangeFields } from '@/features/inventory/components/DateRangeFields'
import { ProductPicker } from '@/features/inventory/components/ProductPicker'
import records from '@/features/inventory/Records.module.css'
import { useSession } from '@/features/session/session'
import { ListPager } from '@/shared/api/ListPager'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { apiPath, useListParams } from '@/shared/hooks/useListParams'
import type { ListParams } from '@/shared/hooks/useListParams'
import { readDateRange } from '@/shared/lib/dateRange'
import { formatDateTime } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { TYPE_LABEL, auditTitle, changeText, fieldLabel, readAudit } from './model'
import type { AuditType } from './model'

const TYPES = Object.keys(TYPE_LABEL) as AuditType[]

function Entries({ path, list }: { path: string; list: ListParams }) {
  const query = useQuery(path, readAudit)
  return (
    <QueryView query={query} label="Cargando historial">
      {(data) =>
        data.total === 0 ? (
          <EmptyState icon={<History size={20} />} title="No hay cambios que mostrar" description="El historial empieza cuando se instaló esta función. Prueba también con otros filtros." />
        ) : (
          <>
            <ul role="list" className={records.receipts}>
              {data.items.map((entry) => (
                <li key={entry.id}>
                  <details>
                    <summary>
                      <span className={records.main}>
                        <strong>
                          {auditTitle(entry)}: {entry.entityLabel}
                        </strong>
                        <span className={records.muted}>
                          {formatDateTime(entry.occurredAt)} · {entry.userName ?? 'Configuración inicial'}
                          {entry.importFile ? ` · Desde ${entry.importFile}` : null}
                        </span>
                      </span>
                      <span className="num">{pluralize(entry.changes.length, 'dato', 'datos')}</span>
                    </summary>
                    <ul role="list" className={records.lines}>
                      {entry.changes.map((change) => (
                        <li key={change.field}>
                          <span className={records.muted}>{fieldLabel(change.field)}</span>
                          <span className={records.value}>{changeText(change, entry.action)}</span>
                        </li>
                      ))}
                    </ul>
                  </details>
                </li>
              ))}
            </ul>
            <ListPager label="Paginación del historial" list={list} data={data} disabled={query.loading} />
          </>
        )
      }
    </QueryView>
  )
}

/** Quién cambió qué y cuándo. `?tipo=producto&producto=<id>` muestra todo lo de un producto. */
export function AuditScreen() {
  const { items: products } = useCatalog()
  const { can } = useSession()
  const list = useListParams()
  const { params, page, pageSize, set } = list
  const header = <PageHeader title="Historial de cambios" description="Quién cambió el catálogo y los accesos, cuándo y qué datos." />
  if (!can('access.manage')) {
    return (
      <>
        {header}
        <Card>
          <EmptyState title="Tu cuenta no puede ver el historial" description="Solo lo consulta quien administra los accesos." />
        </Card>
      </>
    )
  }

  const type = TYPES.find((value) => value === params.get('tipo')) ?? ''
  const product = type === 'producto' ? (products.find((item) => String(item.id) === params.get('producto')) ?? null) : null
  const range = readDateRange(params)
  return (
    <>
      {header}
      <Card flush>
        <div className={records.filter}>
          <Select
            label="Mostrar"
            value={type}
            onChange={(event) => {
              set({ tipo: event.target.value, producto: null })
            }}
          >
            <option value="">Todo</option>
            {TYPES.map((value) => (
              <option key={value} value={value}>
                {TYPE_LABEL[value]}
              </option>
            ))}
          </Select>
          {product ? (
            <p className={records.chip}>
              <span>
                Producto: <strong>{product.name}</strong>
              </span>
              <Button
                size="sm"
                variant="ghost"
                icon={<X size={14} />}
                onClick={() => {
                  set({ producto: null })
                }}
              >
                Ver todos
              </Button>
            </p>
          ) : type === 'producto' ? (
            <ProductPicker
              label="Filtrar por producto"
              action="Ver"
              items={products}
              onPick={(item) => {
                set({ producto: String(item.id) })
              }}
            />
          ) : null}
          <DateRangeFields range={range} onChange={set} />
        </div>
        {range.valid ? (
          <Entries path={apiPath('/audit-log', { page, pageSize, type, entityId: product?.id, from: range.from, to: range.to })} list={list} />
        ) : (
          <EmptyState title="Revisa las fechas" description="Corrige el campo marcado para ver el historial." />
        )}
      </Card>
    </>
  )
}
