import { useEffect } from 'react'
import { Pager } from '@/design-system'
import { LIST_PAGE_SIZES } from '@/shared/hooks/useListParams'
import type { ListParams } from '@/shared/hooks/useListParams'
import type { Page } from './client'

/** Paginación de una lista del servidor cuya página está en la dirección. */
export function ListPager({ label, list, data, disabled }: { label: string; list: ListParams; data: Page<unknown>; disabled: boolean }) {
  const { page, pageSize, set } = list
  const pageCount = Math.max(1, Math.ceil(data.total / pageSize))
  // La página puede dejar de existir: una dirección guardada o menos resultados que antes.
  const missing = page > pageCount
  useEffect(() => {
    if (missing) set({ pagina: String(pageCount) })
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `set` cambia en cada render.
  }, [missing, pageCount])
  return (
    <Pager
      label={label}
      pageSizes={LIST_PAGE_SIZES}
      page={Math.min(page, pageCount)}
      pageCount={pageCount}
      from={Math.min((page - 1) * pageSize + 1, data.total)}
      to={Math.min((page - 1) * pageSize + data.items.length, data.total)}
      total={data.total}
      pageSize={pageSize}
      disabled={disabled}
      onPageChange={(next) => {
        set({ pagina: String(next) })
      }}
      onPageSizeChange={(size) => {
        set({ filas: String(size) })
      }}
    />
  )
}
