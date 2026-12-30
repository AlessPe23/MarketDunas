import type { ReactNode } from 'react'
import { cx } from '@/shared/lib/cx'
import styles from './StatCard.module.css'

export interface StatCardProps {
  label: string
  value: string
  detail?: ReactNode
  icon: ReactNode
  /** `brand`: indicador principal de la pantalla (uno como máximo). */
  tone?: 'default' | 'warning' | 'brand'
}

/** Indicador: etiqueta, cifra y contexto. Usar pocos por pantalla y solo con cifras que orienten una decisión. */
export function StatCard({ label, value, detail, icon, tone = 'default' }: StatCardProps) {
  return (
    <div className={cx(styles.card, tone !== 'default' && styles[tone])}>
      <div className={styles.top}>
        <p className={styles.label}>{label}</p>
        <span className={styles.icon} aria-hidden="true">
          {icon}
        </span>
      </div>
      <div>
        <p className={cx(styles.value, 'num')}>{value}</p>
        {detail ? <p className={styles.detail}>{detail}</p> : null}
      </div>
    </div>
  )
}
