import { DifferencesScreen } from '@/features/adjustments/DifferencesScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function DifferencesPage() {
  useDocumentTitle('Diferencias de inventario')
  return <DifferencesScreen />
}
