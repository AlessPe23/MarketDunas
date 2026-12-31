import { useSearchParams } from 'react-router'

export const LIST_PAGE_SIZES = [10, 25, 50] as const
const DEFAULT_SIZE = 25

export interface ListParams {
  params: URLSearchParams
  page: number
  pageSize: number
  /** Cambia filtros de la dirección (vacío o nulo los quita). Vuelve a la primera página salvo que se indique `pagina`. */
  set: (changes: Readonly<Record<string, string | null>>) => void
}

/** Filtros y página en la dirección: se conservan al cambiar de página, al recargar y al volver atrás. */
export function useListParams(): ListParams {
  const [params, setParams] = useSearchParams()
  const page = Number(params.get('pagina'))
  const size = Number(params.get('filas'))
  return {
    params,
    page: Number.isSafeInteger(page) && page > 0 ? Math.min(page, 1_000_000) : 1,
    pageSize: LIST_PAGE_SIZES.find((option) => option === size) ?? DEFAULT_SIZE,
    set: (changes) => {
      // Se parte de la dirección vigente y no de la del último render: dos cambios seguidos no se pisan.
      const next = new URLSearchParams(window.location.search)
      for (const [name, value] of Object.entries<string | null>({ pagina: null, ...changes })) {
        if (value) next.set(name, value)
        else next.delete(name)
      }
      setParams(next, { replace: true, preventScrollReset: true })
    },
  }
}

/** Ruta de la API con sus filtros; omite los vacíos. */
export function apiPath(path: string, filters: Readonly<Record<string, string | number | null | undefined>>): string {
  const search = new URLSearchParams()
  for (const [name, value] of Object.entries(filters)) if (value !== null && value !== undefined && value !== '') search.set(name, String(value))
  return `${path}?${search.toString()}`
}
