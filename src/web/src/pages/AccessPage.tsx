import { AccessScreen } from '@/features/access/AccessScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function AccessPage() {
  useDocumentTitle('Accesos')
  return <AccessScreen />
}
