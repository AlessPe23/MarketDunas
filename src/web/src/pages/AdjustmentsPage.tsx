import { AdjustmentsScreen } from '@/features/adjustments/AdjustmentsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function AdjustmentsPage() {
  useDocumentTitle('Conteos y ajustes')
  return <AdjustmentsScreen />
}
