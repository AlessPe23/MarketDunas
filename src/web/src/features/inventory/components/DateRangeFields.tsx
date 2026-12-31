import { Input } from '@/design-system'
import { DAY_LIMITS } from '@/shared/lib/dateRange'
import type { DateRange } from '@/shared/lib/dateRange'
import styles from '../Records.module.css'

/** Filtro por fecha inicial y final. Ambos días están incluidos. */
export function DateRangeFields({ range, onChange }: { range: DateRange; onChange: (changes: Record<string, string>) => void }) {
  return (
    <div className={styles.dates}>
      <Input
        type="date"
        label="Desde"
        {...DAY_LIMITS}
        value={range.from}
        error={range.errors.from}
        onChange={(event) => {
          onChange({ desde: event.target.value })
        }}
      />
      <Input
        type="date"
        label="Hasta"
        {...DAY_LIMITS}
        value={range.to}
        error={range.errors.to}
        onChange={(event) => {
          onChange({ hasta: event.target.value })
        }}
      />
    </div>
  )
}
