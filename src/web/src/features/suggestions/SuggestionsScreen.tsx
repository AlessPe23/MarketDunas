import { useMemo, useState } from 'react'
import { Link } from 'react-router'
import { Button, Card, Dialog, EmptyState, MEDIA, PageHeader, Select } from '@/design-system'
import { ClipboardCheck, Plus, ShoppingBasket } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { withUnit } from '@/features/inventory/domain/quantity'
import { useSession } from '@/features/session/session'
import { ListPager } from '@/shared/api/ListPager'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { apiPath, useListParams } from '@/shared/hooks/useListParams'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatWhen } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { EngineStatus } from './components/EngineStatus'
import { RequestDialog } from './components/RequestDialog'
import { SearchFilter } from './components/SearchFilter'
import { SuggestionDetail } from './components/SuggestionDetail'
import { readSuggestion, readSuggestions, withProducts } from './domain/model'
import { useSuggestions } from './state/suggestionsContext'
import styles from './SuggestionsScreen.module.css'

const SORTS = [
  { value: '', api: '-date', label: 'Más recientes primero' },
  { value: 'antiguas', api: 'date', label: 'Más antiguas primero' },
  { value: 'nombre', api: 'name', label: 'Producto, de la A a la Z' },
  { value: 'nombre-desc', api: '-name', label: 'Producto, de la Z a la A' },
] as const

/** Detalle de una sugerencia que no está en la página visible, por ejemplo al llegar desde Reposición. */
function LinkedDetail({ id }: { id: number }) {
  const { items } = useCatalog()
  const query = useQuery(`/purchase-suggestions/${id}`, readSuggestion)
  return (
    <QueryView query={query} label="Cargando la sugerencia">
      {(record) => withProducts([record], items).map((suggestion) => <SuggestionDetail key={id} suggestion={suggestion} />)}
    </QueryView>
  )
}

/** Sugerencias por evaluar: lista paginada por el servidor y detalle. `?sugerencia=<id>` elige una y `?solicitar=<producto>` abre la solicitud. */
export function SuggestionsScreen() {
  const { items, activeItems } = useCatalog()
  const { can } = useSession()
  const { pending, query: index } = useSuggestions()
  const wide = useMediaQuery(MEDIA.sidebarExpanded)
  const list = useListParams()
  const { params, page, pageSize, set } = list
  const search = params.get('buscar') ?? ''
  const sort = SORTS.find((entry) => entry.value === params.get('orden')) ?? SORTS[0]
  const query = useQuery(apiPath('/purchase-suggestions', { decided: 'false', search, sort: sort.api, page, pageSize }), readSuggestions)
  const [requesting, setRequesting] = useState(false)
  const allowed = can('suggestions.manage')
  const initial = activeItems.find((item) => String(item.id) === params.get('solicitar')) ?? null

  const visible = useMemo(() => withProducts(query.data?.items ?? [], items), [query.data, items])
  const requestedId = pending.find((entry) => String(entry.id) === params.get('sugerencia'))?.id
  const selected = visible.find((entry) => entry.id === requestedId) ?? (requestedId === undefined ? visible[0] : undefined)
  const select = (id: number | null) => {
    set({ sugerencia: id === null ? null : String(id), pagina: String(page) })
  }
  /** Cambiar los filtros o la página deja de mostrar la sugerencia elegida antes. */
  const browse = { ...list, set: (changes: Readonly<Record<string, string | null>>) => { set({ sugerencia: null, ...changes }) } }
  const requestButton = (
    <Button
      variant={pending.length > 0 ? 'secondary' : 'primary'}
      icon={<Plus size={16} />}
      onClick={() => {
        setRequesting(true)
      }}
    >
      Solicitar sugerencias
    </Button>
  )

  return (
    <>
      <PageHeader
        title="Sugerencias de compra"
        description="Productos que conviene revisar antes de comprar. Tú decides: la aplicación no envía pedidos al proveedor."
        actions={
          <>
            {allowed ? requestButton : null}
            {pending.length > 0 ? (
              <Link to="/evaluacion" className={styles.primaryLink}>
                <ClipboardCheck size={16} aria-hidden="true" />
                Evaluar {pluralize(pending.length, 'pendiente', 'pendientes')}
              </Link>
            ) : null}
          </>
        }
      />
      <EngineStatus />
      <QueryView query={index} label="Cargando sugerencias">
        {() =>
          pending.length === 0 ? (
            <Card>
              <EmptyState icon={<ShoppingBasket size={20} />} title="No hay sugerencias por evaluar" description="Elige los productos que piensas comprar y registra tu decisión sobre cada uno." />
            </Card>
          ) : (
            <>
              <div className={styles.filters}>
                <SearchFilter
                  className={styles.search}
                  label="Buscar sugerencias"
                  placeholder="Buscar producto, código o proveedor"
                  initial={search}
                  onSearch={(text) => {
                    browse.set({ buscar: text })
                  }}
                />
                <Select
                  label="Ordenar"
                  hideLabel
                  value={sort.value}
                  onChange={(event) => {
                    browse.set({ orden: event.target.value })
                  }}
                >
                  {SORTS.map((entry) => (
                    <option key={entry.value} value={entry.value}>
                      {entry.label}
                    </option>
                  ))}
                </Select>
              </div>
              <QueryView query={query} label="Cargando sugerencias">
              {(data) => data.total === 0 ? (
                <Card>
                  <EmptyState title="Ninguna sugerencia coincide" description="Prueba con otra búsqueda." />
                </Card>
              ) : (
                <div className={styles.layout}>
                  <Card flush title={pluralize(data.total, 'producto por evaluar', 'productos por evaluar')} description={sort.label}>
                    <ul role="list" className={styles.list}>
                      {visible.map((entry) => (
                        <li key={entry.id}>
                          <button
                            type="button"
                            className={styles.item}
                            aria-current={wide && entry === selected ? 'true' : undefined}
                            aria-haspopup={wide ? undefined : 'dialog'}
                            onClick={() => {
                              select(entry.id)
                            }}
                          >
                            <ProductImage product={entry.product} />
                            <span className={styles.itemBody}>
                              <span className={styles.itemName}>{entry.product.name}</span>
                              <span className={styles.itemNone}>
                                {entry.stockAtCalculation === null ? 'Sin existencia registrada' : `Había ${withUnit(entry.stockAtCalculation, entry.product.unit)}`} · {formatWhen(entry.requestedAt)}
                              </span>
                            </span>
                          </button>
                        </li>
                      ))}
                    </ul>
                    <ListPager label="Paginación de sugerencias" list={browse} data={data} disabled={query.loading} />
                  </Card>
                  {wide && (selected ?? requestedId) !== undefined ? (
                    <Card className={styles.detail}>
                      {selected ? <SuggestionDetail key={selected.id} suggestion={selected} /> : requestedId !== undefined ? <LinkedDetail key={requestedId} id={requestedId} /> : null}
                    </Card>
                  ) : null}
                </div>
              )}
              </QueryView>
            </>
          )
        }
      </QueryView>
      {!wide && requestedId !== undefined && query.data ? (
        <Dialog
          open
          variant="sheet"
          title={selected?.product.name ?? 'Sugerencia de compra'}
          className={styles.sheet}
          onOpenChange={(open) => {
            if (!open) select(null)
          }}
        >
          {selected ? <SuggestionDetail suggestion={selected} headingLevel="none" /> : <LinkedDetail id={requestedId} />}
        </Dialog>
      ) : null}
      {allowed && (requesting || initial) ? (
        <RequestDialog
          key={initial?.id ?? 'new'}
          initial={initial}
          onSaved={query.reload}
          onClose={() => {
            setRequesting(false)
            if (params.has('solicitar')) set({ solicitar: null })
          }}
        />
      ) : null}
    </>
  )
}
