import { useState } from 'react'
import type { ReactNode } from 'react'
import { Pager } from '@/design-system'
import { PAGE_SIZES } from '@/features/inventory/hooks/useInventoryView'
import { QueryView } from '@/shared/api/QueryView'
import type { Page } from '@/shared/api/client'
import { useQuery } from '@/shared/api/useQuery'

interface PagedQueryProps<T> {
  /** Ruta con sus filtros y sin paginación. Usarla también como `key` para volver a la primera página al filtrar. */
  path: string
  read: (json: unknown) => Page<T>
  label: string
  empty: ReactNode
  children: (items: readonly T[]) => ReactNode
}

/** Lista paginada por el servidor. */
export function PagedQuery<T>({ path, read, label, empty, children }: PagedQueryProps<T>) {
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[1])
  const query = useQuery(`${path}${path.includes('?') ? '&' : '?'}page=${page}&pageSize=${pageSize}`, read)
  return (
    <QueryView query={query} label={`Cargando ${label}`}>
      {({ items, total }) =>
        total === 0 ? (
          empty
        ) : (
          <>
            {children(items)}
            <Pager
              label={`Paginación de ${label}`}
              pageSizes={PAGE_SIZES}
              page={page}
              pageCount={Math.max(1, Math.ceil(total / pageSize))}
              from={(page - 1) * pageSize + 1}
              to={(page - 1) * pageSize + items.length}
              total={total}
              pageSize={pageSize}
              disabled={query.loading}
              onPageChange={setPage}
              onPageSizeChange={(size) => {
                setPageSize(size)
                setPage(1)
              }}
            />
          </>
        )
      }
    </QueryView>
  )
}
