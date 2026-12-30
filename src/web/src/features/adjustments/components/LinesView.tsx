import { DataTable, IconButton, MEDIA } from '@/design-system'
import { AlertTriangle, Trash2 } from '@/design-system/icons'
import records from '@/features/inventory/Records.module.css'
import { MOVEMENT_KIND_LABEL } from '@/features/inventory/data/movements'
import { signedWithSymbol, withSymbol } from '@/features/inventory/domain/quantity'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatDateTime } from '@/shared/lib/dates'
import type { AdjustmentLine } from '../domain/model'
import styles from '../Adjustments.module.css'

const registered = (line: AdjustmentLine) => (line.registeredQuantity === null ? 'Sin dato' : withSymbol(line.registeredQuantity, line.unitSymbol))
const difference = (line: AdjustmentLine) => (line.difference === '0' ? 'Sin diferencia' : signedWithSymbol(line.difference, line.unitSymbol))

function Notes({ line }: { line: AdjustmentLine }) {
  const { correction, movement } = line
  // Una merma se aplica al saldo vigente: si cambió, el resultado final difiere de lo anotado.
  const moved = movement !== null && line.registeredQuantity !== null && movement.balanceBefore !== line.registeredQuantity
  return (
    <>
      {correction ? (
        <span className={records.muted}>
          Corrige {(MOVEMENT_KIND_LABEL[correction.reason ?? correction.type] ?? correction.type).toLowerCase()} del {formatDateTime(correction.occurredAt)}: decía {signedWithSymbol(correction.recordedQuantity, line.unitSymbol)}, debió ser{' '}
          {signedWithSymbol(correction.correctQuantity, line.unitSymbol)}
        </span>
      ) : null}
      {moved ? (
        <span className={records.muted}>
          Al autorizarse había {withSymbol(movement.balanceBefore, line.unitSymbol)} y quedaron {withSymbol(movement.balanceAfter, line.unitSymbol)}
        </span>
      ) : null}
      {line.problem ? (
        <span className={styles.problem}>
          <AlertTriangle size={14} aria-hidden="true" />
          {line.problem}
        </span>
      ) : null}
    </>
  )
}

/** Productos de la solicitud: saldo registrado, saldo que quedaría y diferencia. */
export function LinesView({ lines, applied, onRemove }: { lines: readonly AdjustmentLine[]; applied: boolean; onRemove?: (line: AdjustmentLine) => void }) {
  const compact = !useMediaQuery(MEDIA.compact)
  const result = applied ? 'Quedó en' : 'Quedaría en'
  const remove = (line: AdjustmentLine) =>
    onRemove ? (
      <IconButton
        label={`Quitar ${line.productName}`}
        icon={<Trash2 size={16} />}
        onClick={() => {
          onRemove(line)
        }}
      />
    ) : null
  const final = (line: AdjustmentLine) => withSymbol(line.movement?.balanceAfter ?? line.correctedQuantity, line.unitSymbol)
  if (compact) {
    return (
      <ul role="list" className={records.cards} aria-label="Productos de la solicitud">
        {lines.map((line) => (
          <li key={line.productId}>
            <span className={records.main}>
              <strong>{line.productName}</strong>
              <span className={records.muted}>
                Registrado: {registered(line)} · {result} {final(line)}
              </span>
              <Notes line={line} />
            </span>
            <span className={styles.cardEnd}>
              <strong className="num">{difference(line)}</strong>
              {remove(line)}
            </span>
          </li>
        ))}
      </ul>
    )
  }
  return (
    <DataTable caption="Productos de la solicitud" minWidth="46rem">
      <thead>
        <tr>
          <th scope="col">Producto</th>
          <th scope="col">Fecha</th>
          <th scope="col" className="end">
            Saldo registrado
          </th>
          <th scope="col" className="end">
            {result}
          </th>
          <th scope="col" className="end">
            Diferencia
          </th>
          {onRemove ? (
            <th scope="col">
              <span className="sr-only">Quitar</span>
            </th>
          ) : null}
        </tr>
      </thead>
      <tbody>
        {lines.map((line) => (
          <tr key={line.productId}>
            <td>
              <span className={records.main}>
                <strong>{line.productName}</strong>
                <span className={records.muted}>{line.productCode}</span>
                <Notes line={line} />
              </span>
            </td>
            <td className={records.nowrap}>{formatDateTime(line.observedAt)}</td>
            <td className="end num">{registered(line)}</td>
            <td className="end num">{final(line)}</td>
            <td className="end num">
              <strong>{difference(line)}</strong>
            </td>
            {onRemove ? <td>{remove(line)}</td> : null}
          </tr>
        ))}
      </tbody>
    </DataTable>
  )
}
