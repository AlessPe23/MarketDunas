import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Button, Card, Dialog, EmptyState, MEDIA, PageHeader, SearchInput } from '@/design-system'
import { ClipboardCheck, Plus, ShoppingBasket } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { withUnit } from '@/features/inventory/domain/quantity'
import { matchesSearch } from '@/features/inventory/domain/query'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { useMediaQuery } from '@/shared/hooks/useMediaQuery'
import { formatWhen } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { EngineStatus } from './components/EngineStatus'
import { RequestDialog } from './components/RequestDialog'
import { SuggestionDetail } from './components/SuggestionDetail'
import { useSuggestions } from './state/suggestionsContext'
import styles from './SuggestionsScreen.module.css'

/** Sugerencias por evaluar: lista y detalle. `?sugerencia=<id>` elige una y `?solicitar=<producto>` abre la solicitud. */
export function SuggestionsScreen() {
  const { activeItems } = useCatalog()
  const { can } = useSession()
  const { pending, pendingTotal, query: list } = useSuggestions()
  const wide = useMediaQuery(MEDIA.sidebarExpanded)
  const [params, setParams] = useSearchParams()
  const [query, setQuery] = useState('')
  const [requesting, setRequesting] = useState(false)
  const allowed = can('suggestions.manage')
  const initial = activeItems.find((item) => String(item.id) === params.get('solicitar')) ?? null

  const visible = pending.filter((entry) => matchesSearch(entry.product, query))
  const requested = pending.find((entry) => String(entry.id) === params.get('sugerencia'))
  const selected = requested && visible.includes(requested) ? requested : visible[0]
  const select = (id: number | null) => {
    setParams(id === null ? {} : { sugerencia: String(id) }, { replace: true, preventScrollReset: true })
  }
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
                Evaluar {pluralize(pendingTotal, 'pendiente', 'pendientes')}
              </Link>
            ) : null}
          </>
        }
      />
      <EngineStatus />
      <QueryView query={list} label="Cargando sugerencias">
        {() =>
          pending.length === 0 ? (
            <Card>
              <EmptyState icon={<ShoppingBasket size={20} />} title="No hay sugerencias por evaluar" description="Elige los productos que piensas comprar y registra tu decisión sobre cada uno." />
            </Card>
          ) : (
            <>
              <div className={styles.filters}>
                <SearchInput
                  className={styles.search}
                  label="Buscar sugerencias"
                  placeholder="Buscar producto, código o proveedor"
                  value={query}
                  onChange={(event) => {
                    setQuery(event.target.value)
                  }}
                />
                {pendingTotal > pending.length ? <p>Se muestran {pending.length} de {pendingTotal}. Aparecerán más al evaluarlas.</p> : null}
              </div>
              {visible.length === 0 ? (
                <Card>
                  <EmptyState title="Ninguna sugerencia coincide" description="Prueba con otra búsqueda." />
                </Card>
              ) : (
                <div className={styles.layout}>
                  <Card flush title={pluralize(visible.length, 'producto por evaluar', 'productos por evaluar')} description="De la solicitud más reciente a la más antigua">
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
                  </Card>
                  {wide && selected ? (
                    <Card className={styles.detail}>
                      <SuggestionDetail key={selected.id} suggestion={selected} />
                    </Card>
                  ) : null}
                </div>
              )}
            </>
          )
        }
      </QueryView>
      {!wide && requested ? (
        <Dialog
          open
          variant="sheet"
          title={requested.product.name}
          className={styles.sheet}
          onOpenChange={(open) => {
            if (!open) select(null)
          }}
        >
          <SuggestionDetail suggestion={requested} headingLevel="none" />
        </Dialog>
      ) : null}
      {allowed && (requesting || initial) ? (
        <RequestDialog
          key={initial?.id ?? 'new'}
          initial={initial}
          onClose={() => {
            setRequesting(false)
            if (params.has('solicitar')) setParams({}, { replace: true })
          }}
        />
      ) : null}
    </>
  )
}
