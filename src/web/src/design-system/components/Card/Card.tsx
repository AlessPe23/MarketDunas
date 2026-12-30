import { useId } from 'react'
import type { ReactNode } from 'react'
import { cx } from '@/shared/lib/cx'
import styles from './Card.module.css'

export interface CardProps {
  title?: string
  description?: ReactNode
  /** Acción o etiqueta alineada a la derecha del título. */
  action?: ReactNode
  footer?: ReactNode
  /** Sin márgenes interiores: para listas y tablas que llegan al borde. */
  flush?: boolean
  className?: string
  children: ReactNode
}

/** Superficie base del sistema. Con `title` es una región con nombre accesible. */
export function Card({ title, description, action, footer, flush, className, children }: CardProps) {
  const id = useId()
  return (
    <section className={cx(styles.card, className)} aria-labelledby={title ? id : undefined}>
      {title ? (
        <header className={styles.header}>
          <div className={styles.headText}>
            <h2 id={id}>{title}</h2>
            {description ? <p className={styles.description}>{description}</p> : null}
          </div>
          {action ? <div className={styles.action}>{action}</div> : null}
        </header>
      ) : null}
      <div className={cx(styles.body, flush && styles.flush)}>{children}</div>
      {footer ? <footer className={styles.footer}>{footer}</footer> : null}
    </section>
  )
}
