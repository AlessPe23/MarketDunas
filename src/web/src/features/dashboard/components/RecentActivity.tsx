import { useMemo } from 'react'
import { ArrowDownLeft, ArrowUpRight, Check, PencilLine, X } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { movementLabel, readMovements } from '@/features/inventory/data/movements'
import { signedWithSymbol } from '@/features/inventory/domain/quantity'
import { STATUS_LABEL, readSuggestions, statusOf, withProducts } from '@/features/suggestions/domain/model'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { cx } from '@/shared/lib/cx'
import { formatWhen } from '@/shared/lib/dates'
import styles from '../DashboardScreen.module.css'

const VISIBLE = 8
const ICON = { movement: ArrowDownLeft, removal: ArrowUpRight, pending: Check, accepted: Check, modified: PencilLine, rejected: X } as const
interface Event {
  id: string
  kind: keyof typeof ICON
  title: string
  detail: string
  at: string
}

/** Últimos movimientos de existencias y decisiones de compra guardados en el servidor. */
export function RecentActivity() {
  const { items } = useCatalog()
  const movements = useQuery(`/stock-movements?pageSize=${VISIBLE}`, readMovements)
  const decisions = useQuery(`/purchase-suggestions?decided=true&pageSize=${VISIBLE}`, readSuggestions)
  const events = useMemo(() => {
    const moved = (movements.data?.items ?? []).map((entry): Event => ({
      id: `m${entry.id}`,
      kind: entry.quantity.startsWith('-') ? 'removal' : 'movement',
      title: movementLabel(entry),
      detail: `${signedWithSymbol(entry.quantity, entry.unitSymbol)} de ${entry.productName}`,
      at: entry.occurredAt,
    }))
    const decided = withProducts(decisions.data?.items ?? [], items).flatMap((entry): Event[] =>
      entry.decision ? [{ id: `d${entry.id}`, kind: statusOf(entry), title: `Sugerencia ${STATUS_LABEL[statusOf(entry)].toLowerCase()}`, detail: entry.product.name, at: entry.decision.decidedAt }] : [],
    )
    return [...moved, ...decided].sort((a, b) => Date.parse(b.at) - Date.parse(a.at)).slice(0, VISIBLE)
  }, [movements.data, decisions.data, items])

  return (
    <QueryView query={movements} label="Cargando movimientos">
      {() => (
        <QueryView query={decisions} label="Cargando decisiones">
          {() =>
            events.length === 0 ? (
              <p className={styles.rowSub}>Los movimientos de inventario y las decisiones de compra aparecerán aquí.</p>
            ) : (
              <ol role="list" className={styles.timeline}>
                {events.map((event) => {
                  const Icon = ICON[event.kind]
                  return (
                    <li key={event.id} className={styles.event}>
                      <span className={cx(styles.eventIcon, event.kind in styles && styles[event.kind])} aria-hidden="true">
                        <Icon size={14} />
                      </span>
                      <div className={styles.rowText}>
                        <p className={styles.eventTitle}>{event.title}</p>
                        <p className={styles.rowSub}>{event.detail}</p>
                        <p className={styles.eventTime}>{formatWhen(event.at)}</p>
                      </div>
                    </li>
                  )
                })}
              </ol>
            )
          }
        </QueryView>
      )}
    </QueryView>
  )
}
