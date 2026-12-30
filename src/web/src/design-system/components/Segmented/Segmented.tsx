import type { ReactNode } from 'react'
import styles from './Segmented.module.css'

export interface SegmentedOption<T extends string> {
  value: T
  label: string
  icon?: ReactNode
  count?: number
}

export interface SegmentedProps<T extends string> {
  /** Nombre accesible del grupo. */
  label: string
  options: readonly SegmentedOption<T>[]
  value: T
  onChange: (value: T) => void
  className?: string
}

/** Conmutador de vistas o filtro de una sola opción. Botones de alternancia nativos (aria-pressed). */
export function Segmented<T extends string>({ label, options, value, onChange, className }: SegmentedProps<T>) {
  return (
    <div role="group" aria-label={label} className={[styles.group, className].filter(Boolean).join(' ')}>
      {options.map((option) => (
        <button
          key={option.value}
          type="button"
          className={styles.option}
          aria-pressed={option.value === value}
          onClick={() => {
            onChange(option.value)
          }}
        >
          {option.icon ? <span aria-hidden="true" className={styles.icon}>{option.icon}</span> : null}
          {option.label}
          {option.count === undefined ? null : <span className={`${styles.count ?? ''} num`}>{option.count.toLocaleString('es-PE')}</span>}
        </button>
      ))}
    </div>
  )
}
