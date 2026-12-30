import { Link } from 'react-router'
import { Card, EmptyState, PageHeader, StatCard } from '@/design-system'
import { Banknote, Boxes, Check, ClipboardCheck, Package } from '@/design-system/icons'
import { readSummary } from '@/features/dashboard/summary'
import type { DashboardSummary } from '@/features/dashboard/summary'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { pluralize } from '@/shared/lib/plural'
import styles from './IndicatorsScreen.module.css'

const NUMBER = new Intl.NumberFormat('es-PE')
const VISIBLE = 12
const percent = (part: number, total: number) => (total === 0 ? 0 : Math.round((part / total) * 100))

function Figures({ summary: { products, stock, suggestions, categories } }: { summary: DashboardSummary }) {
  const decided = suggestions.accepted + suggestions.modified + suggestions.rejected
  const tracked = stock.inStock + stock.out
  const largest = Math.max(1, ...categories.map((category) => category.products))
  const decisions = [
    { label: 'Aceptadas', help: 'Se tomó la cantidad propuesta', count: suggestions.accepted },
    { label: 'Modificadas', help: 'Se decidió otra cantidad', count: suggestions.modified },
    { label: 'Rechazadas', help: 'Se decidió no comprar', count: suggestions.rejected },
  ]
  return (
    <>
      <div className={styles.stats}>
        <StatCard tone="brand" label="Productos con existencia registrada" value={`${percent(tracked, products.active)} %`} detail={`${NUMBER.format(tracked)} de ${NUMBER.format(products.active)}`} icon={<Boxes size={18} />} />
        <StatCard label="Con existencia mayor que cero" value={NUMBER.format(stock.inStock)} detail={`${NUMBER.format(stock.out)} agotados`} icon={<Check size={18} />} />
        <StatCard label="Decisiones de compra" value={NUMBER.format(decided)} detail={pluralize(suggestions.pending, 'pendiente', 'pendientes')} icon={<ClipboardCheck size={18} />} />
        <StatCard label="Categorías con productos" value={NUMBER.format(categories.filter((category) => category.id !== null).length)} detail={`${NUMBER.format(products.active)} productos activos`} icon={<Package size={18} />} />
      </div>
      <div className={styles.grid}>
        <Card title="Productos por categoría" description={categories.length > VISIBLE ? `Las ${VISIBLE} con más productos` : 'Productos activos'}>
          {categories.length === 0 ? (
            <EmptyState title="Todavía no hay productos" description="Regístralos o impórtalos desde el catálogo." action={<Link to="/catalogo">Ir al catálogo</Link>} />
          ) : (
            <ul role="list" className={styles.categories}>
              {categories.slice(0, VISIBLE).map((category) => (
                <li key={category.id ?? 'none'}>
                  <span className={styles.categoryName}>{category.name ?? 'Sin categoría'}</span>
                  <span className="num">
                    <strong>{NUMBER.format(category.products)}</strong> · {NUMBER.format(category.inStock)} con existencia
                  </span>
                  <span className={styles.track} aria-hidden="true">
                    <span style={{ width: `${(category.products / largest) * 100}%` }} />
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title="Decisiones sobre sugerencias" description="Desde que se usa el sistema">
          <ul role="list" className={styles.rotation}>
            {decisions.map((entry) => (
              <li key={entry.label}>
                <span>
                  <strong>{entry.label}</strong>
                  <span className={styles.help}>{entry.help}</span>
                </span>
                <span className="num">
                  {NUMBER.format(entry.count)}
                  {decided > 0 ? ` · ${percent(entry.count, decided)} %` : null}
                </span>
              </li>
            ))}
          </ul>
        </Card>
      </div>
      <Card title="Ventas y rotación">
        <EmptyState icon={<Banknote size={20} />} title="Aún no hay ventas registradas" description="Los productos más vendidos y la rotación se mostrarán cuando el registro de ventas esté en uso." />
      </Card>
    </>
  )
}

/** Indicadores del catálogo, las existencias y las decisiones, calculados en el servidor. */
export function IndicatorsScreen() {
  const summary = useQuery('/dashboard', readSummary)
  return (
    <>
      <PageHeader title="Indicadores" description="Cobertura del inventario, composición del catálogo y resultado de las decisiones de compra." />
      <QueryView query={summary} label="Cargando indicadores" rows={8}>
        {(data) => <Figures summary={data} />}
      </QueryView>
    </>
  )
}
