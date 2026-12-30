import type { ReactNode } from 'react'
import { AlertCircle } from 'lucide-react'
import styles from './FormAlert.module.css'

/** Error general de un formulario o una acción. Se anuncia al aparecer. */
export function FormAlert({ children }: { children: ReactNode }) {
  return (
    <p className={styles.alert} role="alert">
      <AlertCircle size={18} aria-hidden="true" />
      <span>{children}</span>
    </p>
  )
}
