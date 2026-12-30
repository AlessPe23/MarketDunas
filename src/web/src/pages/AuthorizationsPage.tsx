import { AuthorizationsScreen } from '@/features/adjustments/AuthorizationsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function AuthorizationsPage() {
  useDocumentTitle('Autorizaciones')
  return <AuthorizationsScreen />
}
