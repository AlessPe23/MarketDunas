import { Link, useSearchParams } from 'react-router'
import { Card, EmptyState, FormAlert, PageHeader, Segmented } from '@/design-system'
import { CheckCircle2, Info, Scale } from '@/design-system/icons'
import records from '@/features/inventory/Records.module.css'
import { signedWithSymbol, withSymbol } from '@/features/inventory/domain/quantity'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { formatDateTime } from '@/shared/lib/dates'
import { formatQuantity } from '@/shared/lib/decimal'
import { pluralize } from '@/shared/lib/plural'
import { PagedQuery } from './components/PagedQuery'
import { StatusBadge } from './components/badges'
import { DIFFERENCE_REASONS, REASON_LABEL, readDifferences, readReconciliation, requestName } from './domain/model'
import type { Reason } from './domain/model'
import styles from './Adjustments.module.css'

const ABOUT: Readonly<Partial<Record<Reason, string>>> = {
  diferencia_conteo: 'Causa sin confirmar. Un faltante puede incluir ventas, que MarketDunas todavía no registra.',
  merma: 'Solo pérdidas comprobadas, con su observación.',
  deterioro: 'Solo mercadería dañada o vencida comprobada, con su observación.',
  error_registro: 'Correcciones de movimientos mal anotados. No son pérdidas.',
}

/** Diferencias por motivo. Se consultan por separado: no se suman entre sí como pérdidas. */
export function DifferencesScreen() {
  const { can } = useSession()
  const [params, setParams] = useSearchParams()
  const reason = DIFFERENCE_REASONS.find((value) => value === params.get('motivo')) ?? 'diferencia_conteo'
  const path = `/stock-differences?reason=${reason}`
  return (
    <>
      <PageHeader title="Diferencias de inventario" description="Lo que cambió, o cambiaría al autorizarse, por conteos, pérdidas y correcciones." />
      <div className={styles.stack}>
        <Card flush>
          <div className={styles.section}>
            <Segmented
              label="Motivo"
              options={DIFFERENCE_REASONS.map((value) => ({ value, label: REASON_LABEL[value] }))}
              value={reason}
              onChange={(value) => {
                setParams({ motivo: value }, { replace: true })
              }}
            />
            <p className={styles.note}>
              <Info size={16} aria-hidden="true" />
              {ABOUT[reason]}
            </p>
          </div>
          <PagedQuery key={path} path={path} read={readDifferences} label="diferencias" empty={<EmptyState icon={<Scale size={20} />} title="Sin diferencias por este motivo" description="Aparecerán al presentar solicitudes con diferencias." />}>
            {(items) => (
              <ul role="list" className={records.cards}>
                {items.map((item) => (
                  <li key={`${item.adjustmentId}-${item.productId}`} className={styles.request}>
                    <span className={records.main}>
                      <strong>{item.productName}</strong>
                      <span className={records.muted}>
                        {withSymbol(item.registeredQuantity, item.unitSymbol)} registrado, {withSymbol(item.correctedQuantity, item.unitSymbol)} según la solicitud
                      </span>
                      <span className={records.muted}>
                        <Link to={`/ajustes/${item.adjustmentId}`} className={styles.link}>
                          {requestName(item.adjustmentId)}
                        </Link>{' '}
                        · {item.requestedBy} · {formatDateTime(item.observedAt)}
                      </span>
                    </span>
                    <span className={styles.state}>
                      <strong className="num">{signedWithSymbol(item.difference, item.unitSymbol)}</strong>
                      <StatusBadge status={item.status} />
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </PagedQuery>
        </Card>
        {can('inventory.authorize') ? <ReconciliationCard /> : null}
      </div>
    </>
  )
}

/** Comprueba que cada existencia sea la suma de sus movimientos. */
function ReconciliationCard() {
  const query = useQuery('/stock-reconciliation', readReconciliation)
  return (
    <Card title="Existencias y movimientos" description="Cada existencia debe ser igual a la suma de sus movimientos.">
      <QueryView query={query} label="Comprobando existencias" rows={1}>
        {({ products, mismatches }) =>
          mismatches.length === 0 ? (
            <p className={styles.note}>
              <CheckCircle2 size={16} aria-hidden="true" />
              {products === 0 ? 'Todavía no hay existencias que comprobar.' : `${pluralize(products, 'producto comprobado', 'productos comprobados')}: todo coincide.`}
            </p>
          ) : (
            <div className={styles.form}>
              <FormAlert>{pluralize(mismatches.length, 'producto no coincide', 'productos no coinciden')}. Avisa a quien administra el sistema antes de seguir registrando.</FormAlert>
              <ul role="list" className={styles.mismatches}>
                {mismatches.map((row) => (
                  <li key={row.productId}>
                    {row.productName} ({row.productCode}): existencia {row.balance === null ? 'Sin dato' : formatQuantity(row.balance)}, movimientos {row.movementsTotal === null ? 'ninguno' : formatQuantity(row.movementsTotal)}
                  </li>
                ))}
              </ul>
            </div>
          )
        }
      </QueryView>
    </Card>
  )
}
