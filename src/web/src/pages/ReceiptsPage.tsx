import { ReceiptsScreen } from '@/features/inventory/ReceiptsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function ReceiptsPage() {
  useDocumentTitle('Entradas de mercadería')
  return <ReceiptsScreen />
}
