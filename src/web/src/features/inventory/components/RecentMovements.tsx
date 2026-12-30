import { Link } from 'react-router'
import { ArrowRight } from '@/design-system/icons'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { formatDateTime } from '@/shared/lib/dates'
import { MOVEMENT_LABEL, readMovements } from '../data/movements'
import { withSymbol } from '../domain/quantity'
import styles from './RecentMovements.module.css'

/** Últimos movimientos de un producto, leídos del historial del servidor. */
export function RecentMovements({ productId }: { productId: number }) {
  const query = useQuery(`/stock-movements?productId=${productId}&pageSize=5`, readMovements)
  return (
    <section className={styles.section} aria-labelledby="movements-title">
      <h3 id="movements-title">Últimos movimientos</h3>
      <QueryView query={query} label="Cargando movimientos" rows={2}>
        {({ items, total }) =>
          items.length === 0 ? (
            <p className={styles.muted}>Todavía no tiene movimientos. Su existencia aparecerá cuando registres la primera entrada.</p>
          ) : (
            <>
              <ul role="list" className={styles.list}>
                {items.map((movement) => (
                  <li key={movement.id}>
                    <span>
                      {MOVEMENT_LABEL[movement.type] ?? movement.type}
                      <span className={styles.muted}>{formatDateTime(movement.occurredAt)}</span>
                    </span>
                    <strong className="num">+{withSymbol(movement.quantity, movement.unitSymbol)}</strong>
                  </li>
                ))}
              </ul>
              <Link to={`/movimientos?producto=${productId}`} className={styles.link}>
                Ver historial ({total})
                <ArrowRight size={14} aria-hidden="true" />
              </Link>
            </>
          )
        }
      </QueryView>
    </section>
  )
}
