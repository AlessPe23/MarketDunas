import { DashboardScreen } from '@/features/dashboard/DashboardScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function DashboardPage() {
  useDocumentTitle('Panel general')
  return <DashboardScreen />
}
