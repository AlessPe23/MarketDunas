import { MovementsScreen } from '@/features/inventory/MovementsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function MovementsPage() {
  useDocumentTitle('Movimientos de inventario')
  return <MovementsScreen />
}
