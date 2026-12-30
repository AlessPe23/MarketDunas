import { SuggestionsScreen } from '@/features/suggestions/SuggestionsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function SuggestionsPage() {
  useDocumentTitle('Sugerencias de compra')
  return <SuggestionsScreen />
}
