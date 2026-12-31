import { AuditScreen } from '@/features/audit/AuditScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function AuditPage() {
  useDocumentTitle('Historial de cambios')
  return <AuditScreen />
}
