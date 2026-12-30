import { CatalogScreen } from '@/features/catalog/CatalogScreen'
import { useDocumentTitle } from '@/shared/hooks/useDocumentTitle'

export function CatalogPage() {
  useDocumentTitle('Catálogo de productos')
  return <CatalogScreen />
}
