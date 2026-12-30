import { LineChart } from '@/design-system/icons'
import { useQuery } from '@/shared/api/useQuery'
import { formatDate } from '@/shared/lib/dates'
import styles from './EngineStatus.module.css'

interface EngineSummary {
  status: 'available' | 'not_integrated'
  model: { name: string; version: string; generatedAt: string } | null
  metrics: readonly { name: string; value: string }[]
}
const readStatus = (json: unknown) => json as EngineSummary

/** Estado real del motor predictivo según el servidor. */
export function EngineStatus() {
  const { data } = useQuery('/forecasts/status', readStatus)
  if (!data) return null
  return (
    <p className={styles.engine}>
      <LineChart size={16} aria-hidden="true" />
      {data.model ? (
        <span>
          <strong>
            Pronóstico de {data.model.name} {data.model.version},
          </strong>{' '}
          generado el {formatDate(data.model.generatedAt)}
          {data.metrics.length > 0 ? ` · ${data.metrics.map((metric) => `${metric.name}: ${metric.value}`).join(' · ')}` : null}
        </span>
      ) : (
        <span>
          <strong>Motor predictivo: pendiente de integración.</strong> Mientras tanto, tú defines la cantidad al evaluar cada producto.
        </span>
      )}
    </p>
  )
}
