import { useEffect, useMemo, useRef } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Card, EmptyState, IconButton, PageHeader, Segmented } from '@/design-system'
import { Check, ChevronLeft, ChevronRight, ClipboardCheck, History } from '@/design-system/icons'
import { ProductImage } from '@/features/catalog/components/ProductImage'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { useQuery } from '@/shared/api/useQuery'
import { DecisionForm } from './components/DecisionForm'
import { DecisionHistory } from './components/DecisionHistory'
import { EngineStatus } from './components/EngineStatus'
import { Justification, SuggestionFigures } from './components/SuggestionFacts'
import { readSuggestion, withProducts } from './domain/model'
import { useSuggestions } from './state/suggestionsContext'
import styles from './EvaluationScreen.module.css'

type View = 'pending' | 'history'

interface EvaluationProps {
  id: number
  position: number
  total: number
  onMove: (step: 1 | -1) => void
  onDecided: () => void
}

/** Una sugerencia, leída del servidor. Los botones para moverse no se desmontan mientras carga: así conservan el foco. */
function Evaluation({ id, position, total, onMove, onDecided }: EvaluationProps) {
  const { items } = useCatalog()
  const { can } = useSession()
  const query = useQuery(`/purchase-suggestions/${id}`, readSuggestion)
  const current = useMemo(() => (query.data ? withProducts([query.data], items)[0] : undefined), [query.data, items])
  const titleRef = useRef<HTMLHeadingElement>(null)
  const focusNext = useRef(false)
  const loadedId = current?.id
  useEffect(() => {
    if (loadedId === undefined || !focusNext.current) return
    focusNext.current = false
    titleRef.current?.focus()
  }, [loadedId])

  return (
    <div className={styles.layout}>
      <Card>
        <div className={styles.context}>
          <div className={styles.head}>
            {current ? <ProductImage product={current.product} size="lg" /> : null}
            <div className={styles.titles}>
              {current ? (
                <>
                  <h2 ref={titleRef} tabIndex={-1} className={styles.title}>
                    {current.product.name}
                  </h2>
                  <p className={styles.meta}>
                    {current.product.code} · {current.product.category?.name ?? 'Sin categoría'}
                  </p>
                </>
              ) : null}
            </div>
            <div className={styles.pager}>
              <span className="num">
                {position} de {total}
              </span>
              <IconButton
                variant="secondary"
                label="Sugerencia anterior"
                icon={<ChevronLeft size={16} />}
                disabled={position === 1}
                onClick={() => {
                  onMove(-1)
                }}
              />
              <IconButton
                variant="secondary"
                label="Sugerencia siguiente"
                icon={<ChevronRight size={16} />}
                disabled={position >= total}
                onClick={() => {
                  onMove(1)
                }}
              />
            </div>
          </div>
          <QueryView query={query} label="Cargando la sugerencia">
            {() =>
              current ? (
                <>
                  <SuggestionFigures suggestion={current} />
                  <section className={styles.why}>
                    <h3>Datos de la solicitud</h3>
                    <Justification suggestion={current} />
                  </section>
                </>
              ) : (
                <EmptyState title="El producto no está en tu copia del catálogo" description="Vuelve a cargar la página para ver los productos registrados hace poco." />
              )
            }
          </QueryView>
        </div>
      </Card>
      <Card className={styles.decision} title="Tu decisión">
        {!can('suggestions.manage') ? (
          <p>Tu cuenta puede consultar las sugerencias, pero no decidir sobre ellas.</p>
        ) : current ? (
          <DecisionForm
            key={current.id}
            suggestion={current}
            onDecided={() => {
              focusNext.current = true
              onDecided()
            }}
          />
        ) : null}
      </Card>
    </div>
  )
}

/** Evaluación una a una: contexto a la izquierda y decisión a la derecha. `?vista=anteriores` muestra el historial. */
export function EvaluationScreen() {
  const { pending, query } = useSuggestions()
  const [params, setParams] = useSearchParams()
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
              { value: 'pending', label: 'Por evaluar', icon: <ClipboardCheck size={16} />, count: pending.length },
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
                <Evaluation
                  id={current.id}
                  position={index + 1}
                  total={pending.length}
                  onMove={(step) => {
                    go(pending[index + step]?.id)
                  }}
                  onDecided={() => {
                    go((pending[index + 1] ?? pending[index - 1])?.id)
                  }}
                />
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
