import { useState } from 'react'
import { Link } from 'react-router'
import { Card, EmptyState, PageHeader, StatCard, StockBar } from '@/design-system'
import { AlertTriangle, ArrowRight, Boxes, CheckCircle2, CircleSlash, MinusCircle, Package, Sparkles, Truck } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { StockStateBadge } from '@/features/inventory/components/StockStateBadge'
import { withUnit } from '@/features/inventory/domain/quantity'
import { sortItems } from '@/features/inventory/domain/query'
import { classifyStock } from '@/features/inventory/domain/stock'
import { STOCK_STATE_LABEL } from '@/features/inventory/domain/types'
import type { StockState } from '@/features/inventory/domain/types'
import { readSuggestions, withProducts } from '@/features/suggestions/domain/model'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { cx } from '@/shared/lib/cx'
import { formatWhen } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { ReceiptsChart } from './components/ReceiptsChart'
import { RecentActivity } from './components/RecentActivity'
import styles from './DashboardScreen.module.css'
import { readSummary } from './summary'
import type { DashboardSummary } from './summary'

const TODAY = new Intl.DateTimeFormat('es-PE', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
const NUMBER = new Intl.NumberFormat('es-PE')
const PERCENT = new Intl.NumberFormat('es-PE', { style: 'percent', maximumFractionDigits: 1 })
const VISIBLE = 5

function greeting(hour: number) {
  if (hour < 12) return 'Buenos días'
  return hour < 19 ? 'Buenas tardes' : 'Buenas noches'
}

const STATES: readonly { state: StockState; tone: 'success' | 'danger' | 'neutral'; icon: typeof Package; count: (stock: DashboardSummary['stock']) => number }[] = [
  { state: 'in-stock', tone: 'success', icon: CheckCircle2, count: (stock) => stock.inStock },
  { state: 'out', tone: 'danger', icon: CircleSlash, count: (stock) => stock.out },
  { state: 'unknown', tone: 'neutral', icon: MinusCircle, count: (stock) => stock.unknown },
]

/** Las más recientes. Se leen aparte: el total sale del resumen. */
function PendingSuggestions() {
  const { items } = useCatalog()
  const query = useQuery(`/purchase-suggestions?decided=false&pageSize=${VISIBLE}`, readSuggestions)
  return (
    <QueryView query={query} label="Cargando sugerencias">
      {({ items: records }) => records.length === 0 ? (
        <EmptyState title="No hay sugerencias por evaluar" description="Solicita sugerencias para los productos que piensas comprar." />
      ) : (
        <ul role="list" className={styles.rows}>
          {withProducts(records, items).map((entry) => (
            <li key={entry.id}>
              <Link to={`/evaluacion?sugerencia=${entry.id}`} className={styles.product}>
                <ProductImage product={entry.product} />
                <span className={styles.rowText}>
                  <span className={styles.rowTitle}>{entry.product.name}</span>
                  <span className={styles.rowSub}>{formatWhen(entry.requestedAt)}</span>
                </span>
                <span className={cx(styles.stock, 'num')}>{entry.product.stock === null ? null : withUnit(entry.product.stock, entry.product.unit)}</span>
                <span className={styles.badge}>
                  <StockStateBadge state={classifyStock(entry.product)} />
                </span>
              </Link>
            </li>
          ))}
        </ul>
      )}
    </QueryView>
  )
}

function Figures({ summary }: { summary: DashboardSummary }) {
  const { products, stock, receipts, suggestions, weeks } = summary
  const { activeItems } = useCatalog()
  const out = sortItems(activeItems.filter((item) => classifyStock(item) === 'out'), 'name', 'asc').slice(0, VISIBLE)
  const decided = suggestions.accepted + suggestions.modified + suggestions.rejected

  return (
    <>
      <div className={styles.stats}>
        <StatCard tone="brand" label="Sugerencias por evaluar" value={NUMBER.format(suggestions.pending)} detail={pluralize(decided, 'decisión registrada', 'decisiones registradas')} icon={<Sparkles size={18} />} />
        <StatCard tone={stock.out > 0 ? 'warning' : 'default'} label="Productos agotados" value={NUMBER.format(stock.out)} detail={`${NUMBER.format(stock.unknown)} sin existencia registrada`} icon={<AlertTriangle size={18} />} />
        <StatCard label="Entradas de los últimos 30 días" value={NUMBER.format(receipts.last30Days)} detail={pluralize(receipts.productsLast30Days, 'producto recibido', 'productos recibidos')} icon={<Truck size={18} />} />
        <StatCard label="Productos activos" value={NUMBER.format(products.active)} detail={`${NUMBER.format(products.withoutPrice)} sin precio · ${NUMBER.format(products.withoutSupplier)} sin proveedor`} icon={<Package size={18} />} />
      </div>

      <div className={styles.grid}>
        <Card className={styles.chart} title="Mercadería recibida" description="Entradas por semana, de lunes a domingo">
          {weeks.some((week) => week.receipts > 0) ? (
            <ReceiptsChart weeks={weeks} />
          ) : (
            <EmptyState icon={<Truck size={20} />} title="Sin entradas en las últimas 12 semanas" description="Registra la mercadería que recibes y aquí verás cómo evoluciona." action={<Link to="/entradas">Ir a Entradas</Link>} />
          )}
        </Card>

        <Card className={styles.summary} title="Resumen de existencias" description={pluralize(products.active, 'producto activo', 'productos activos')}>
          <StockBar segments={STATES.map(({ tone, count }) => ({ tone, value: count(stock) }))} />
          <ul role="list" className={styles.states}>
            {STATES.map(({ state, tone, icon: Icon, count }) => (
              <li key={state}>
                <Link to={`/inventario?estado=${state}`} className={styles.stateLink}>
                  <span className={cx(styles.stateIcon, styles[tone])}>
                    <Icon size={16} aria-hidden="true" />
                  </span>
                  <span className={styles.stateName}>{STOCK_STATE_LABEL[state]}</span>
                  <span className={cx(styles.statePercent, 'num')}>{products.active > 0 ? PERCENT.format(count(stock) / products.active) : null}</span>
                  <strong className="num">{NUMBER.format(count(stock))}</strong>
                </Link>
              </li>
            ))}
          </ul>
          <p className={styles.footnote}>«Sin dato» son los productos que todavía no tienen una carga inicial autorizada.</p>
        </Card>

        <Card
          flush
          className={styles.suggestions}
          title="Sugerencias de compra"
          description="Productos que esperan tu decisión"
          footer={
            <Link to="/sugerencias" className={styles.more}>
              Ir a Sugerencias
              <ArrowRight size={14} aria-hidden="true" />
            </Link>
          }
        >
          <PendingSuggestions />
        </Card>

        <Card className={styles.activity} title="Actividad reciente" description="Entradas y decisiones de compra">
          <RecentActivity />
        </Card>

        <Card
          flush
          className={styles.attention}
          title="Productos agotados"
          description="Tuvieron existencia registrada y ahora están en cero"
          footer={
            <Link to="/reposicion" className={styles.more}>
              Ir a Reposición
              <ArrowRight size={14} aria-hidden="true" />
            </Link>
          }
        >
          {out.length === 0 ? (
            <EmptyState icon={<Boxes size={20} />} title="No hay productos agotados" description="Los que lleguen a cero aparecerán aquí." />
          ) : (
            <ul role="list" className={styles.rows}>
              {out.map((item) => (
                <li key={item.id}>
                  <Link to={`/inventario?buscar=${encodeURIComponent(item.code)}`} className={styles.product}>
                    <ProductImage product={item} />
                    <span className={styles.rowText}>
                      <span className={styles.rowTitle}>{item.name}</span>
                      <span className={styles.rowSub}>{item.category?.name ?? 'Sin categoría'}</span>
                    </span>
                    <span className={cx(styles.stock, 'num')}>{item.stock === null ? null : withUnit(item.stock, item.unit)}</span>
                    <span className={styles.badge}>
                      <StockStateBadge state={classifyStock(item)} />
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
    </>
  )
}

/** Panel general: todas las cifras se calculan en el servidor al abrirlo. */
export function DashboardScreen() {
  const [now] = useState(() => new Date())
  const summary = useQuery('/dashboard', readSummary)
  return (
    <>
      <PageHeader
        title="Panel general"
        description={`${greeting(now.getHours())}. Este es el resumen del minimarket para hoy, ${TODAY.format(now)}.`}
        actions={
          <Link to="/evaluacion" className={styles.primaryLink}>
            Evaluar sugerencias
            <ArrowRight size={16} aria-hidden="true" />
          </Link>
        }
      />
      <QueryView query={summary} label="Cargando el panel" rows={8}>
        {(data) => <Figures summary={data} />}
      </QueryView>
    </>
  )
}
