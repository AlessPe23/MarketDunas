import type { ReactNode } from 'react'
import { useScrollable } from '@/shared/hooks/useScrollable'
import styles from './DataTable.module.css'

export interface DataTableProps {
  /** Descripción accesible de la tabla. */
  caption: string
  /** Ancho mínimo antes de desplazarse en horizontal. */
  minWidth?: string
  children: ReactNode
}

/** Tabla nativa con el estilo común. Clase global `end` en th/td para alinear cifras a la derecha. */
export function DataTable({ caption, minWidth, children }: DataTableProps) {
  const [ref, scrolls] = useScrollable<HTMLDivElement>()
  return (
    <div ref={ref} className={styles.scroller} tabIndex={scrolls ? 0 : undefined} role={scrolls ? 'region' : undefined} aria-label={scrolls ? `${caption} (desplazable)` : undefined}>
      <table className={styles.table} style={minWidth ? { minWidth } : undefined}>
        <caption className="sr-only">{caption}</caption>
        {children}
      </table>
    </div>
  )
}
