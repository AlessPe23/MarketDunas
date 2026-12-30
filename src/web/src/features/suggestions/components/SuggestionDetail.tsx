import { Link } from 'react-router'
import { ArrowRight } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { formatMoney } from '@/shared/lib/decimal'
import type { Suggestion } from '../domain/model'
import { Justification, SuggestionFigures } from './SuggestionFacts'
import styles from './SuggestionDetail.module.css'

/** Detalle de una sugerencia por evaluar. */
export function SuggestionDetail({ suggestion, headingLevel = 'h2' }: { suggestion: Suggestion; headingLevel?: 'h2' | 'none' }) {
  const { product } = suggestion
  return (
    <div className={styles.detail}>
      <div className={styles.head}>
        <ProductImage product={product} size="lg" />
        <div className={styles.titles}>
          {headingLevel === 'h2' ? <h2 className={styles.title}>{product.name}</h2> : null}
          <p className={styles.meta}>
            {product.code} · {product.category?.name ?? 'Sin categoría'} · Venta {product.salePrice === null ? 'sin precio' : formatMoney(product.salePrice)}
          </p>
        </div>
      </div>
      <SuggestionFigures suggestion={suggestion} />
      <section className={styles.block}>
        <h3>Datos de la solicitud</h3>
        <Justification suggestion={suggestion} />
      </section>
      <div className={styles.action}>
        <p>Todavía no se ha tomado una decisión.</p>
        <Link to={`/evaluacion?sugerencia=${suggestion.id}`} className={styles.cta}>
          Evaluar
          <ArrowRight size={16} aria-hidden="true" />
        </Link>
      </div>
    </div>
  )
}
