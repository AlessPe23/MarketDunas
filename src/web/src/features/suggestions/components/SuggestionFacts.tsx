import { withUnit } from '@/features/inventory/domain/quantity'
import { formatDate, formatDateTime, formatDay } from '@/shared/lib/dates'
import { formatMoney, lineAmount } from '@/shared/lib/decimal'
import { pluralize } from '@/shared/lib/plural'
import { reasonText } from '../domain/model'
import type { Suggestion } from '../domain/model'
import styles from './SuggestionFacts.module.css'

/** Tres lecturas independientes. No se presentan como una operación: la regla de cantidad todavía no está definida. */
export function SuggestionFigures({ suggestion }: { suggestion: Suggestion }) {
  const { product, stockAtCalculation: stock, forecast, suggestedQuantity } = suggestion
  const cost = lineAmount(suggestedQuantity, product.purchasePrice)
  return (
    <dl className={styles.figures}>
      <div>
        <dt>Existencia al solicitar</dt>
        <dd className="num">{stock === null ? 'Sin dato' : withUnit(stock, product.unit)}</dd>
        <dd className={styles.caption}>{stock === null ? 'Sin entradas registradas' : product.stock === null ? null : `Ahora hay ${withUnit(product.stock, product.unit)}`}</dd>
      </div>
      <div>
        <dt>Demanda estimada</dt>
        <dd className="num">{forecast ? withUnit(forecast.predictedQuantity, product.unit) : 'Sin pronóstico'}</dd>
        <dd className={styles.caption}>{forecast ? `Del ${formatDay(forecast.periodStart)} al ${formatDay(forecast.periodEnd)}` : 'Motor pendiente'}</dd>
      </div>
      <div className={styles.result}>
        <dt>Cantidad sugerida</dt>
        <dd className="num">{suggestedQuantity === null ? 'Por definir' : withUnit(suggestedQuantity, product.unit)}</dd>
        <dd className={styles.caption}>{suggestedQuantity === null ? 'La decides tú' : cost === null ? 'Sin precio de compra' : `Cuesta aprox. ${formatMoney(cost)}`}</dd>
      </div>
    </dl>
  )
}

/** Datos con los que se guardó la solicitud. */
export function Justification({ suggestion }: { suggestion: Suggestion }) {
  const { product, forecast, leadTimeDays, suggestedQuantity } = suggestion
  return (
    <ul className={styles.reasons}>
      {suggestedQuantity === null ? <li>{reasonText(suggestion.unavailableReason)}</li> : null}
      {forecast ? (
        <li>
          Pronóstico del modelo <strong>{forecast.modelName}</strong>, versión {forecast.modelVersion}, generado el {formatDate(forecast.generatedAt)}.
        </li>
      ) : null}
      <li>
        {product.supplier ? (
          <>
            Proveedor: <strong>{product.supplier.name}</strong>
            {leadTimeDays === null ? ', sin plazo de entrega indicado.' : `, entrega en ${pluralize(leadTimeDays, 'día', 'días')}.`}
          </>
        ) : (
          'El producto no tiene un proveedor asignado.'
        )}
      </li>
      <li>
        Solicitud de {suggestion.requestedBy}: {formatDateTime(suggestion.requestedAt)}
      </li>
    </ul>
  )
}
