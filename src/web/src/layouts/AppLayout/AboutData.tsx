import { useState } from 'react'
import { Dialog } from '@/design-system'
import { Info } from '@/design-system/icons'
import { cx } from '@/shared/lib/cx'
import styles from './AppLayout.module.css'

/** Acceso discreto que explica de dónde salen las cifras. Evita repetir avisos en cada pantalla. */
export function AboutData({ compact = false }: { compact?: boolean }) {
  const [open, setOpen] = useState(false)
  return (
    <div className={styles.about}>
      <button
        type="button"
        className={cx(styles.aboutButton, compact && styles.aboutCompact)}
        aria-haspopup="dialog"
        onClick={() => {
          setOpen(true)
        }}
      >
        <Info size={18} aria-hidden="true" />
        <span className={compact ? 'sr-only' : undefined}>Acerca de los datos</span>
      </button>
      <Dialog open={open} onOpenChange={setOpen} title="Acerca de los datos" description="Qué representa cada cifra de la aplicación">
        <dl className={styles.aboutList}>
          <div>
            <dt>Productos y precios</dt>
            <dd>Son los que se registran o importan en el catálogo. Los precios de compra solo figuran si alguien los anota.</dd>
          </div>
          <div>
            <dt>Existencias</dt>
            <dd>Nacen de un conteo físico autorizado (carga inicial) y cambian con las entradas y los ajustes. «Sin dato» significa que el producto aún no se ha contado; no es cero.</dd>
          </div>
          <div>
            <dt>Sugerencias de compra</dt>
            <dd>El motor predictivo está pendiente de integración. Mientras tanto, el sistema guarda tus solicitudes y decisiones, pero no propone cantidades.</dd>
          </div>
          <div>
            <dt>Ventas</dt>
            <dd>Todavía no se registran en el sistema, por eso no hay cifras de ventas ni de rotación.</dd>
          </div>
        </dl>
      </Dialog>
    </div>
  )
}
