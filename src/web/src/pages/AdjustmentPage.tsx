import { useParams } from 'react-router'
import { AdjustmentScreen } from '@/features/adjustments/AdjustmentScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'
import { NotFoundPage } from './NotFoundPage'

export function AdjustmentPage() {
  const { id = '' } = useParams()
  useDocumentTitle(`Solicitud ${id}`)
  return /^\d{1,15}$/.test(id) ? <AdjustmentScreen key={id} id={Number(id)} /> : <NotFoundPage />
}
