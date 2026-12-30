import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'
import { InventoryScreen } from '@/features/inventory/InventoryScreen'

export function InventoryPage() {
  useDocumentTitle('Inventario')
  return <InventoryScreen />
}
