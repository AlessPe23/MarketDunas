import type { ReactNode } from 'react'
import { Button, ErrorState, LoadingState } from '@/design-system'
import { RefreshCw } from '@/design-system/icons'
import type { Query } from './useQuery'

/** Muestra la carga o el error de una consulta y, cuando hay datos, su contenido. */
export function QueryView<T>({ query, label, rows = 4, children }: { query: Query<T>; label: string; rows?: number; children: (data: T) => ReactNode }) {
  if (query.data !== null) return <>{children(query.data)}</>
  if (query.loading) return <LoadingState label={label} rows={rows} />
  return (
    <ErrorState
      title="No se pudieron cargar los datos"
      description={query.error?.message}
      action={
        <Button variant="primary" icon={<RefreshCw size={14} />} onClick={query.reload}>
          Reintentar
        </Button>
      }
    />
  )
}
