import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router'
import { Badge, Button, Card, DataTable, DropdownMenu, DropdownMenuItem, DropdownMenuSeparator, EmptyState, IconButton, MEDIA, Pager, SearchInput, Segmented, Select, useToast } from '@/design-system'
import { CheckCircle2, MinusCircle, MoreVertical, X } from '@/design-system/icons'
import { EMPTY_FILTERS, filterBase, paginate, sortItems } from '@/features/inventory/domain/query'
import type { InventoryItem } from '@/features/inventory/domain/model'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { cx } from '@/shared/lib/cx'
import { formatMoney } from '@/shared/lib/decimal'
import { pluralize } from '@/shared/lib/plural'
import { useSession } from '@/features/session/session'
import { ApiError } from '@/shared/api/client'
import { useCatalog } from '../state/catalogContext'
import { BARCODE_KIND, barcodeKind } from '../domain/barcode'
import type { BarcodeKind } from '../domain/barcode'
import { ProductImage } from './ProductImage'
import styles from './CatalogLists.module.css'

const PAGE_SIZES = [10, 25, 50] as const
type StatusFilter = 'all' | 'active' | 'inactive'
type BarcodeFilter = '' | 'none' | BarcodeKind

const matchesBarcode = (codes: readonly string[], filter: BarcodeFilter) =>
  filter === '' || (filter === 'none' ? codes.length === 0 : codes.some((code) => barcodeKind(code) === filter))

function Price({ value }: { value: string | null }) {
  return value === null ? <span className={styles.missing}>Sin precio</span> : <>{formatMoney(value)}</>
}

function Barcodes({ codes }: { codes: readonly string[] }) {
  const [first] = codes
  if (first === undefined) return null
  return (
    <span className={styles.code} title={codes.map((code) => `${code} (${BARCODE_KIND[barcodeKind(code)]})`).join(', ')}>
      Cód. barras {first} · {BARCODE_KIND[barcodeKind(first)]}
      {codes.length > 1 ? ` y ${codes.length - 1} más` : null}
    </span>
  )
}

function StatusTag({ off }: { off: boolean }) {
  return (
    <Badge tone={off ? 'neutral' : 'success'} icon={off ? <MinusCircle size={12} /> : <CheckCircle2 size={12} />}>
      {off ? 'Inactivo' : 'Activo'}
    </Badge>
  )
}

/** Listado de mantenimiento de productos: búsqueda, filtros, paginación y acciones por fila. */
export function ProductList({ onEdit }: { onEdit: (id: number) => void }) {
  const { catalog, items, activeItems, setProductActive } = useCatalog()
  const { can } = useSession()
  const manage = can('catalog.manage')
  const { notify } = useToast()
  const navigate = useNavigate()
  const compact = !useMediaQuery(MEDIA.compact)
  const [query, setQuery] = useState('')
  const [category, setCategory] = useState('')
  const [barcode, setBarcode] = useState<BarcodeFilter>('')
  const [status, setStatus] = useState<StatusFilter>('all')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState<number>(PAGE_SIZES[0])

  const results = useMemo(() => {
    const base = filterBase(items, { ...EMPTY_FILTERS, query, categoryId: category === '' ? null : Number(category) })
    return sortItems(
      base.filter((item) => (status === 'all' || item.isActive === (status === 'active')) && matchesBarcode(item.barcodes, barcode)),
      'name',
      'asc',
    )
  }, [items, query, category, barcode, status])
  const slice = paginate(results, page, pageSize)
  const filtered = query.trim() !== '' || category !== '' || barcode !== '' || status !== 'all'
  const reset = () => {
    setQuery('')
    setCategory('')
    setBarcode('')
    setStatus('all')
    setPage(1)
  }
  const toggle = (item: InventoryItem, active: boolean) => {
    setProductActive(item, active).then(
      () => {
        notify({ title: active ? 'Producto activado' : 'Producto desactivado', description: item.name })
      },
      (reason: unknown) => {
        notify({ title: 'No se guardó el cambio', description: reason instanceof ApiError ? reason.message : undefined })
      },
    )
  }

  const rowMenu = (item: InventoryItem, off: boolean) => manage ? (
      <DropdownMenu label={`Acciones para ${item.code}`} trigger={<IconButton label={`Acciones para ${item.code}`} icon={<MoreVertical size={16} />} />}>
        <DropdownMenuItem
          onSelect={() => {
            onEdit(item.id)
          }}
        >
          Editar producto
        </DropdownMenuItem>
        {can('access.manage') ? (
          <DropdownMenuItem
            onSelect={() => {
              void navigate(`/historial?tipo=producto&producto=${item.id}`)
            }}
          >
            Ver historial de cambios
          </DropdownMenuItem>
        ) : null}
        <DropdownMenuSeparator />
        <DropdownMenuItem
          tone={off ? 'default' : 'danger'}
          onSelect={() => {
            toggle(item, off)
          }}
        >
          {off ? 'Activar producto' : 'Desactivar producto'}
        </DropdownMenuItem>
      </DropdownMenu>
  ) : null

  return (
    <Card flush>
      <div className={styles.toolbar}>
        <SearchInput
          className={styles.search}
          label="Buscar en el catálogo"
          placeholder="Buscar por nombre, SKU o código de barras"
          value={query}
          onChange={(event) => {
            setQuery(event.target.value)
            setPage(1)
          }}
        />
        <Select
          className={styles.filter}
          label="Categoría"
          hideLabel
          value={category}
          onChange={(event) => {
            setCategory(event.target.value)
            setPage(1)
          }}
        >
          <option value="">Todas las categorías</option>
          {catalog.categories.map((entry) => (
            <option key={entry.id} value={entry.id}>
              {entry.name}
            </option>
          ))}
        </Select>
        <Select
          className={styles.filter}
          label="Código de barras"
          hideLabel
          value={barcode}
          onChange={(event) => {
            setBarcode(event.target.value as BarcodeFilter)
            setPage(1)
          }}
        >
          <option value="">Todos los códigos de barras</option>
          <option value="gs1">Códigos GS1</option>
          <option value="internal">Códigos internos</option>
          <option value="wrongCheckDigit">Dígito no GS1</option>
          <option value="none">Sin código de barras</option>
        </Select>
        <Segmented
          label="Estado del producto"
          value={status}
          onChange={(value) => {
            setStatus(value)
            setPage(1)
          }}
          options={[
            { value: 'all', label: 'Todos', count: items.length },
            { value: 'active', label: 'Activos', count: activeItems.length },
            { value: 'inactive', label: 'Inactivos', count: items.length - activeItems.length },
          ]}
        />
        {filtered ? (
          <Button variant="ghost" icon={<X size={14} />} onClick={reset}>
            Quitar filtros
          </Button>
        ) : null}
        <p className={styles.results} role="status">
          {pluralize(results.length, 'resultado', 'resultados')}
        </p>
      </div>
      {items.length === 0 ? (
        <EmptyState title="Todavía no hay productos" description="Regístralos uno por uno o impórtalos desde un archivo de Excel." />
      ) : results.length === 0 ? (
        <EmptyState
          title={status === 'inactive' && !query && !category && !barcode ? 'No hay productos inactivos' : 'Ningún producto coincide'}
          description={status === 'inactive' && !query && !category && !barcode ? 'Los productos que desactives aparecerán aquí.' : 'Prueba con otra búsqueda o quita los filtros.'}
          action={
            <Button variant="primary" onClick={reset}>
              Ver todos
            </Button>
          }
        />
      ) : (
        <>
          {compact ? (
            <ul role="list" className={styles.compactList}>
              {slice.items.map((item) => {
                const off = !item.isActive
                return (
                  <li key={item.id}>
                    <ProductImage product={item} />
                    <div className={styles.entryText}>
                      <button
                        type="button"
                        disabled={!manage}
                        className={cx(styles.name, styles.wrapName)}
                        onClick={() => {
                          onEdit(item.id)
                        }}
                      >
                        {item.name}
                      </button>
                      <span className={styles.code}>
                        {item.code} · {item.category?.name ?? 'Sin categoría'}
                      </span>
                      <Barcodes codes={item.barcodes} />
                      <span className={styles.compactFacts}>
                        <StatusTag off={off} />
                        <strong className="num">
                          <Price value={item.salePrice} />
                        </strong>
                      </span>
                    </div>
                    {rowMenu(item, off)}
                  </li>
                )
              })}
            </ul>
          ) : (
          <DataTable caption="Productos del catálogo" minWidth="60rem">
            <thead>
              <tr>
                <th scope="col">Producto</th>
                <th scope="col">Categoría</th>
                <th scope="col">Proveedor</th>
                <th scope="col">Presentación</th>
                <th scope="col" className="end">
                  Compra
                </th>
                <th scope="col" className="end">
                  Venta
                </th>
                <th scope="col">Estado</th>
                <th scope="col">
                  <span className="sr-only">Acciones</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {slice.items.map((item) => {
                const off = !item.isActive
                return (
                  <tr key={item.id}>
                    <td className={styles.productCell}>
                      <div className={styles.product}>
                      <ProductImage product={item} />
                      <div className={styles.entryText}>
                      <button
                        type="button"
                        disabled={!manage}
                        className={styles.name}
                        title={item.name}
                        onClick={() => {
                          onEdit(item.id)
                        }}
                      >
                        {item.name}
                      </button>
                      <span className={styles.code}>
                        {item.code}
                        {item.brand ? ` · ${item.brand}` : null}
                      </span>
                      <Barcodes codes={item.barcodes} />
                      </div>
                      </div>
                    </td>
                    <td>{item.category?.name ?? <span className={styles.missing}>Sin categoría</span>}</td>
                    <td>
                      <span className={styles.supplier} title={item.supplier?.name}>
                        {item.supplier?.name ?? <span className={styles.missing}>Sin proveedor</span>}
                      </span>
                    </td>
                    <td className={styles.nowrap}>
                      {item.presentation ?? 'No indicada'}
                      <span className={styles.code}>Se cuenta por {item.unit.name.toLowerCase()}</span>
                    </td>
                    <td className="end num">
                      <Price value={item.purchasePrice} />
                    </td>
                    <td className="end num">
                      <strong className={styles.sale}>
                        <Price value={item.salePrice} />
                      </strong>
                    </td>
                    <td>
                      <StatusTag off={off} />
                    </td>
                    <td className={styles.actionCell}>
                      {rowMenu(item, off)}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </DataTable>
          )}
          <Pager
            label="Paginación del catálogo"
            pageSizes={PAGE_SIZES}
            page={slice.page}
            pageCount={slice.pageCount}
            from={slice.from}
            to={slice.to}
            total={slice.total}
            pageSize={pageSize}
            disabled={false}
            onPageChange={setPage}
            onPageSizeChange={(size) => {
              setPageSize(size)
              setPage(1)
            }}
          />
        </>
      )}
    </Card>
  )
}
