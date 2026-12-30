import { IndicatorsScreen } from '@/features/indicators/IndicatorsScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function IndicatorsPage() {
  useDocumentTitle('Indicadores')
  return <IndicatorsScreen />
}
