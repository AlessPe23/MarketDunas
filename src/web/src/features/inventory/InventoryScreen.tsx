import { useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button, EmptyState, MEDIA, PageHeader, Pager, useToast } from '@/design-system'
import { ArrowRight } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { useSession } from '@/features/session/session'
import { ApiError } from '@/shared/api/client'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { cx } from '@/shared/lib/cx'
import { pluralize } from '@/shared/lib/plural'
import { DetailPanel } from './components/DetailPanel'
import { InventoryToolbar } from './components/InventoryToolbar'
import { ProductsTable } from './components/ProductsTable'
import { SelectionBar } from './components/SelectionBar'
import { StatusStrip } from './components/StatusStrip'
import { downloadCsv } from './domain/csv'
import type { InventoryFilters } from './domain/query'
import { STOCK_STATE_ORDER } from './domain/types'
import { PAGE_SIZES, useInventoryView } from './hooks/useInventoryView'
import styles from './InventoryScreen.module.css'

/** Existencias de los productos activos. `?estado=out` y `?buscar=<texto>` fijan los filtros iniciales desde otras pantallas. */
export function InventoryScreen() {
  const { activeItems: items, setProductActive } = useCatalog()
  const { can } = useSession()
  const [params] = useSearchParams()
  const [initialFilters] = useState<Partial<InventoryFilters>>(() => ({
    query: params.get('buscar') ?? '',
    states: new Set(STOCK_STATE_ORDER.filter((state) => state === params.get('estado'))),
  }))
  const view = useInventoryView(items, initialFilters)
  const suppliers = useMemo(() => [...new Set(items.flatMap((item) => (item.supplier ? [item.supplier.name] : [])))].sort((a, b) => a.localeCompare(b, 'es')), [items])
  const { notify } = useToast()
  const compact = !useMediaQuery(MEDIA.compact)
  const docked = useMediaQuery(MEDIA.detailDocked)
  const [deactivating, setDeactivating] = useState(false)
  const [detail, setDetail] = useState<number | null>(null)
  const openerRef = useRef<number | null>(null)

  const active = detail === null ? null : (items.find((item) => item.id === detail) ?? null)
  const activeIndex = active ? view.results.findIndex((item) => item.id === active.id) : -1

  // Devuelve el foco al control que abrió el detalle cuando éste se cierra.
  useEffect(() => {
    if (detail === null && openerRef.current !== null) {
      const id = openerRef.current
      openerRef.current = null
      document.querySelector<HTMLElement>(`[data-opener="${id}"]`)?.focus()
    }
  }, [detail])

  const open = (id: number) => {
    openerRef.current = id
    setDetail(id)
  }
  const step = (delta: number) => {
    const target = view.results[activeIndex + delta]
    if (!target) return
    openerRef.current = target.id
    setDetail(target.id)
    view.actions.setPage(Math.floor((activeIndex + delta) / view.pageSize) + 1)
  }

  const selectedItems = () => items.filter((item) => view.selection.isSelected(item.id))
  const exportSelection = () => {
    const chosen = selectedItems()
    downloadCsv(chosen, 'inventario-marketdunas.csv')
    notify({ title: `Archivo CSV generado con ${pluralize(chosen.length, 'producto', 'productos')}`, description: view.selection.outsideFilter > 0 ? `Incluye ${pluralize(view.selection.outsideFilter, 'producto', 'productos')} fuera del filtro.` : undefined })
  }
  const deactivateSelection = async () => {
    setDeactivating(true)
    const chosen = selectedItems()
    let done = 0
    try {
      // De uno en uno: cada producto valida su propia versión y un fallo no deshace los anteriores.
      for (const item of chosen) {
        await setProductActive(item, false)
        done += 1
      }
      view.actions.clearSelection()
      notify({ title: pluralize(done, 'producto desactivado', 'productos desactivados'), description: 'Puedes volver a activarlos desde Catálogo.' })
    } catch (cause) {
      if (!(cause instanceof ApiError)) throw cause
      notify({ title: `Se ${done === 1 ? 'desactivó' : 'desactivaron'} ${done} de ${pluralize(chosen.length, 'producto', 'productos')}`, description: cause.message })
    } finally {
      setDeactivating(false)
    }
  }

  const hasProducts = items.length > 0
  const noResults = hasProducts && view.results.length === 0

  let body: ReactNode
  if (!hasProducts) body = <EmptyState title="Todavía no hay productos" description="Registra o importa productos desde el catálogo para empezar a controlar sus existencias." />
  else if (noResults)
    body = (
      <EmptyState
        title="No hay productos para esta búsqueda"
        description="Ningún producto cumple la búsqueda o los filtros activos. Revisa la ortografía o quita los filtros."
        action={
          <Button variant="primary" onClick={view.actions.clearFilters}>
            Quitar filtros
          </Button>
        }
      />
    )
  else body = <ProductsTable rows={view.slice.items} view={view} compact={compact} activeId={active?.id ?? null} onOpen={open} />

  const showDetail = active !== null

  return (
    <div className={styles.screen}>
      <PageHeader
        title="Inventario"
        description={
          <>
            <span className={styles.total}>{pluralize(items.length, 'producto', 'productos')}</span>
            <span> con su existencia, estado y precio de venta.</span>
          </>
        }
        actions={
          <Link to="/catalogo" className={styles.catalogLink}>
            Ir al catálogo
            <ArrowRight size={16} aria-hidden="true" />
          </Link>
        }
      />
      <StatusStrip counts={view.counts} selected={view.filters.states} figuresAvailable={hasProducts} onToggle={view.actions.toggleState} />
      <div className={cx(styles.layout, showDetail && docked && styles.docked)}>
        <div className={styles.main}>
          <div className={styles.card}>
            <InventoryToolbar
              query={view.filters.query}
              supplier={view.filters.supplier}
              suppliers={suppliers}
              categories={view.categories}
              categoryId={view.filters.categoryId}
              disabled={!hasProducts}
              filtersActive={view.filtersActive}
              onQueryChange={view.actions.setQuery}
              onSupplierChange={view.actions.setSupplier}
              onCategoryChange={view.actions.setCategory}
              onClear={view.actions.clearFilters}
            />
            <p className={styles.resultsLine} aria-live="polite">
              {pluralize(view.results.length, 'resultado', 'resultados')}
            </p>
            <SelectionBar
              count={view.selection.count}
              outsideFilter={view.selection.outsideFilter}
              totalResults={view.results.length}
              allResultsSelected={view.selection.outsideFilter === 0 && view.results.every((item) => view.selection.isSelected(item.id))}
              onSelectAllResults={view.actions.selectAllResults}
              onClearOutside={view.actions.clearSelectionOutsideFilter}
              onClear={view.actions.clearSelection}
              onExport={exportSelection}
              onDeactivate={
                can('catalog.manage')
                  ? () => {
                      if (!deactivating) void deactivateSelection()
                    }
                  : null
              }
            />
            {body}
            {hasProducts && !noResults ? (
              <Pager
                label="Paginación de productos"
                pageSizes={PAGE_SIZES}
                page={view.slice.page}
                pageCount={view.slice.pageCount}
                from={view.slice.from}
                to={view.slice.to}
                total={view.slice.total}
                pageSize={view.pageSize}
                disabled={false}
                onPageChange={view.actions.setPage}
                onPageSizeChange={view.actions.setPageSize}
              />
            ) : null}
          </div>
        </div>
        {showDetail ? (
          <DetailPanel
            product={active}
            position={activeIndex + 1}
            total={view.results.length}
            mode={docked ? 'docked' : 'sheet'}
            onPrevious={() => {
              step(-1)
            }}
            onNext={() => {
              step(1)
            }}
            onClose={() => {
              setDetail(null)
            }}
          />
        ) : null}
      </div>
    </div>
  )
}
