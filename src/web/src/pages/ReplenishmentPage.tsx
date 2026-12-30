import { ReplenishmentScreen } from '@/features/replenishment/ReplenishmentScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function ReplenishmentPage() {
  useDocumentTitle('Reposición')
  return <ReplenishmentScreen />
}
