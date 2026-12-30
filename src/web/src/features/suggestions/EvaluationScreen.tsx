import { useRef } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Card, EmptyState, IconButton, PageHeader, Segmented } from '@/design-system'
import { Check, ChevronLeft, ChevronRight, ClipboardCheck, History } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { DecisionForm } from './components/DecisionForm'
import { DecisionHistory } from './components/DecisionHistory'
import { EngineStatus } from './components/EngineStatus'
import { Justification, SuggestionFigures } from './components/SuggestionFacts'
import { useSuggestions } from './state/suggestionsContext'
import styles from './EvaluationScreen.module.css'

type View = 'pending' | 'history'

/** Evaluación una a una: contexto a la izquierda y decisión a la derecha. `?vista=anteriores` muestra el historial. */
export function EvaluationScreen() {
  const { pending, pendingTotal, query } = useSuggestions()
  const { can } = useSession()
  const [params, setParams] = useSearchParams()
  const productRef = useRef<HTMLHeadingElement>(null)
  const view: View = params.get('vista') === 'anteriores' ? 'history' : 'pending'
  const index = Math.max(0, pending.findIndex((entry) => String(entry.id) === params.get('sugerencia')))
  const current = pending[index]

  const go = (id: number | undefined) => {
    setParams(id === undefined ? {} : { sugerencia: String(id) }, { replace: true, preventScrollReset: true })
  }

  return (
    <>
      <PageHeader
        title="Evaluación de sugerencias"
        description="Decide qué comprar y cuánto. Cada decisión queda guardada con su responsable y su fecha."
        actions={
          <Segmented
            label="Vista"
            value={view}
            onChange={(next) => {
              if (next === 'history') setParams({ vista: 'anteriores' }, { replace: true })
              else go(undefined)
            }}
            options={[
              { value: 'pending', label: 'Por evaluar', icon: <ClipboardCheck size={16} />, count: pendingTotal },
              { value: 'history', label: 'Decisiones anteriores', icon: <History size={16} /> },
            ]}
          />
        }
      />
      {view === 'history' ? (
        <DecisionHistory />
      ) : (
        <>
          <EngineStatus />
          <QueryView query={query} label="Cargando sugerencias">
            {() =>
              current ? (
                <div className={styles.layout}>
                  <Card>
                    <div className={styles.context}>
                      <div className={styles.head}>
                        <ProductImage product={current.product} size="lg" />
                        <div className={styles.titles}>
                          <h2 ref={productRef} tabIndex={-1} className={styles.title}>
                            {current.product.name}
                          </h2>
                          <p className={styles.meta}>
                            {current.product.code} · {current.product.category?.name ?? 'Sin categoría'}
                          </p>
                        </div>
                        <div className={styles.pager}>
                          <span className="num">
                            {index + 1} de {pending.length}
                          </span>
                          <IconButton
                            variant="secondary"
                            label="Sugerencia anterior"
                            icon={<ChevronLeft size={16} />}
                            disabled={index === 0}
                            onClick={() => {
                              go(pending[index - 1]?.id)
                            }}
                          />
                          <IconButton
                            variant="secondary"
                            label="Sugerencia siguiente"
                            icon={<ChevronRight size={16} />}
                            disabled={index >= pending.length - 1}
                            onClick={() => {
                              go(pending[index + 1]?.id)
                            }}
                          />
                        </div>
                      </div>
                      <SuggestionFigures suggestion={current} />
                      <section className={styles.why}>
                        <h3>Datos de la solicitud</h3>
                        <Justification suggestion={current} />
                      </section>
                    </div>
                  </Card>
                  <Card className={styles.decision} title="Tu decisión">
                    {can('suggestions.manage') ? (
                      <DecisionForm
                        key={current.id}
                        suggestion={current}
                        onDecided={() => {
                          go((pending[index + 1] ?? pending[index - 1])?.id)
                          productRef.current?.focus()
                        }}
                      />
                    ) : (
                      <p>Tu cuenta puede consultar las sugerencias, pero no decidir sobre ellas.</p>
                    )}
                  </Card>
                </div>
              ) : (
                <Card>
                  <EmptyState icon={<Check size={24} />} title="No hay sugerencias por evaluar" description="Solicita sugerencias para los productos que piensas comprar." action={<Link to="/sugerencias">Ir a Sugerencias</Link>} />
                </Card>
              )
            }
          </QueryView>
        </>
      )}
    </>
  )
}
