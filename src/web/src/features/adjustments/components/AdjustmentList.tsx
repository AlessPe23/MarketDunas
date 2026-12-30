import { Link } from 'react-router'
import records from '@/features/inventory/Records.module.css'
import { formatDateTime } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { REASON_LABEL, requestName } from '../domain/model'
import type { AdjustmentSummary } from '../domain/model'
import styles from '../Adjustments.module.css'
import { StatusBadge } from './badges'

/** Solicitudes en filas que sirven igual en escritorio y en el teléfono. */
export function AdjustmentList({ items, ownId }: { items: readonly AdjustmentSummary[]; ownId?: number }) {
  return (
    <ul role="list" className={records.cards}>
      {items.map((item) => (
        <li key={item.id} className={styles.request}>
          <span className={records.main}>
            <Link to={`/ajustes/${item.id}`} className={styles.link}>
              {REASON_LABEL[item.reason]} · {requestName(item.id)}
            </Link>
            <span className={records.muted}>
              {item.requestedBy} · {formatDateTime(item.requestedAt ?? item.createdAt)}
              {item.documentReference ? ` · ${item.documentReference}` : null}
            </span>
            {item.requestedById === ownId ? <span className={records.muted}>La presentaste tú: debe decidirla otra persona.</span> : null}
          </span>
          <span className={styles.state}>
            <StatusBadge status={item.status} />
            <span className={records.muted}>{pluralize(item.lines, 'producto', 'productos')}</span>
          </span>
        </li>
      ))}
    </ul>
  )
}
