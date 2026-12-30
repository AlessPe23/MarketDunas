import { ImportScreen } from '@/features/catalog/ImportScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function ImportPage() {
  useDocumentTitle('Importar desde Excel')
  return <ImportScreen />
}
