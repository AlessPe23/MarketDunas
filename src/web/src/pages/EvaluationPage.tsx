import { EvaluationScreen } from '@/features/suggestions/EvaluationScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function EvaluationPage() {
  useDocumentTitle('Evaluación de sugerencias')
  return <EvaluationScreen />
}
