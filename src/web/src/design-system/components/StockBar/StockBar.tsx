import { cx } from '@/shared/lib/cx'
import styles from './StockBar.module.css'

export interface StockBarSegment {
  tone: 'success' | 'warning' | 'danger' | 'neutral'
  value: number
}

/** Barra de composición. Es decorativa: las cifras deben mostrarse como texto junto a ella. */
export function StockBar({ segments }: { segments: readonly StockBarSegment[] }) {
  return (
    <div className={styles.bar} aria-hidden="true">
      {segments.map((segment) => (segment.value > 0 ? <span key={segment.tone} className={cx(styles.segment, styles[segment.tone])} style={{ flex: segment.value }} /> : null))}
    </div>
  )
}

/** Medidor fino 0–100. Decorativo: acompaña siempre a un texto con el valor. */
export function Meter({ percent }: { percent: number }) {
  const value = Math.max(0, Math.min(100, percent))
  return (
    <div className={styles.meter} aria-hidden="true">
      <span className={cx(styles.fill, value < 60 && styles.fillLow, value < 20 && styles.fillOut)} style={{ width: `${Math.max(value, value > 0 ? 3 : 0)}%` }} />
    </div>
  )
}
