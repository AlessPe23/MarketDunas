import { Link } from 'react-router'
import { Card, EmptyState, PageHeader } from '@/design-system'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function NotFoundPage() {
  useDocumentTitle('Página no encontrada')
  return (
    <>
      <PageHeader title="Página no encontrada" />
      <Card>
        <EmptyState title="Esta dirección no existe" description="Revisa la dirección o vuelve al inicio." action={<Link to="/">Ir al panel general</Link>} />
      </Card>
    </>
  )
}
