import { useState } from 'react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { Button, Card, Dialog, EmptyState, FormAlert, PageHeader, useToast } from '@/design-system'
import { ChevronLeft, ClipboardCheck, Info, Pencil } from '@/design-system/icons'
import { useSession } from '@/features/session/session'
import { QueryView } from '@/shared/api/QueryView'
import { api } from '@/shared/api/client'
import { useQuery } from '@/shared/api/useQuery'
import { useSubmit } from '@/shared/api/useSubmit'
import { formatDateTime } from '@/shared/lib/dates'
import { pluralize } from '@/shared/lib/plural'
import { DecisionPanel } from './components/DecisionPanel'
import { LineForm } from './components/LineForm'
import { LinesView } from './components/LinesView'
import { RequestDialog } from './components/RequestDialog'
import { StatusBadge } from './components/badges'
import { REASON_LABEL, readAdjustment, requestName } from './domain/model'
import type { AdjustmentDetail } from './domain/model'
import styles from './Adjustments.module.css'

/** Una solicitud: hoja de conteo mientras es borrador, vista previa antes de presentarla y registro completo después. */
export function AdjustmentScreen({ id }: { id: number }) {
  const query = useQuery(`/stock-adjustments/${id}`, readAdjustment)
  return (
    <>
      <PageHeader
        title={query.data ? `${REASON_LABEL[query.data.request.reason]} · ${requestName(id)}` : requestName(id)}
        actions={
          <Link to="/ajustes" className={styles.back}>
            <ChevronLeft size={16} aria-hidden="true" />
            Conteos y ajustes
          </Link>
        }
      />
      <QueryView query={query} label="Cargando solicitud">
        {(adjustment) => (
          <Content
            adjustment={adjustment}
            onChange={(saved) => {
              query.update(() => saved)
            }}
            onStale={query.reload}
          />
        )}
      </QueryView>
    </>
  )
}

function Content({ adjustment, onChange, onStale }: { adjustment: AdjustmentDetail; onChange: (saved: AdjustmentDetail) => void; onStale: () => void }) {
  const { user, can } = useSession()
  const { request, lines } = adjustment
  const own = request.requestedById === user.id
  const applied = request.status === 'ejecutada'
  return (
    <div className={styles.stack}>
      <Facts adjustment={adjustment} onChange={onChange} editable={own && request.status === 'borrador' && can('inventory.adjust')} />
      {request.status === 'borrador' && own && can('inventory.adjust') ? (
        <Draft adjustment={adjustment} onChange={onChange} onStale={onStale} />
      ) : (
        <Card flush title="Productos" description={summary(adjustment)}>
          {lines.length === 0 ? <EmptyState icon={<ClipboardCheck size={20} />} title="Sin productos" description="No se anotó ninguno." /> : <LinesView lines={lines} applied={applied} />}
        </Card>
      )}
      {request.status === 'pendiente' && can('inventory.authorize') ? (
        own ? (
          <p className={styles.note}>
            <Info size={16} aria-hidden="true" />
            La presentaste tú: debe decidirla otra persona.
          </p>
        ) : (
          <DecisionPanel adjustment={adjustment} onDecided={onChange} onStale={onStale} />
        )
      ) : null}
    </div>
  )
}

const summary = ({ lines, request }: AdjustmentDetail) =>
  request.reason === 'carga_inicial' ? pluralize(lines.length, 'producto contado', 'productos contados') : `${pluralize(lines.length, 'producto', 'productos')}, ${pluralize(lines.filter((line) => line.difference !== '0').length, 'con diferencia', 'con diferencia')}`

function Facts({ adjustment, editable, onChange }: { adjustment: AdjustmentDetail; editable: boolean; onChange: (saved: AdjustmentDetail) => void }) {
  const [editing, setEditing] = useState(false)
  const { request, lines } = adjustment
  const missing = request.reason === 'diferencia_conteo' && lines.some((line) => line.difference.startsWith('-'))
  return (
    <Card
      title="Datos de la solicitud"
      action={
        editable ? (
          <Button
            size="sm"
            icon={<Pencil size={14} />}
            onClick={() => {
              setEditing(true)
            }}
          >
            Editar datos
          </Button>
        ) : null
      }
    >
      <dl className={styles.facts}>
        <Fact name="Estado">
          <StatusBadge status={request.status} />
        </Fact>
        <Fact name="Solicitó">
          {request.requestedBy}
          <span>{request.requestedAt ? `Presentada: ${formatDateTime(request.requestedAt)}` : `Creada: ${formatDateTime(request.createdAt)}`}</span>
        </Fact>
        {request.decidedBy && request.decidedAt ? (
          <Fact name={request.status === 'ejecutada' ? 'Autorizó' : 'Rechazó'}>
            {request.decidedBy}
            <span>{formatDateTime(request.decidedAt)}</span>
          </Fact>
        ) : null}
        <Fact name="Documento">{request.documentReference ?? 'Sin indicar'}</Fact>
        <Fact name="Observación">{request.notes ?? 'Ninguna'}</Fact>
        {request.decisionNote ? <Fact name={request.status === 'rechazada' ? 'Motivo del rechazo' : 'Observación al autorizar'}>{request.decisionNote}</Fact> : null}
      </dl>
      {request.reason === 'diferencia_conteo' ? (
        <p className={styles.note}>
          <Info size={16} aria-hidden="true" />
          Causa sin confirmar. {missing ? 'Un faltante puede incluir ventas, que MarketDunas todavía no registra; no se clasifica como merma ni deterioro.' : 'Una diferencia no se clasifica como merma ni deterioro.'}
        </p>
      ) : null}
      {editing ? (
        <RequestDialog
          current={adjustment}
          onClose={() => {
            setEditing(false)
          }}
          onSaved={(saved) => {
            onChange(saved)
            setEditing(false)
          }}
        />
      ) : null}
    </Card>
  )
}

function Fact({ name, children }: { name: string; children: ReactNode }) {
  return (
    <div>
      <dt>{name}</dt>
      <dd>{children}</dd>
    </div>
  )
}

function Draft({ adjustment, onChange, onStale }: { adjustment: AdjustmentDetail; onChange: (saved: AdjustmentDetail) => void; onStale: () => void }) {
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const [reviewing, setReviewing] = useState(false)
  const [discarding, setDiscarding] = useState(false)
  const { request, lines } = adjustment
  const base = `/stock-adjustments/${request.id}`
  const blocked = lines.some((line) => line.problem !== null)
  const act = (send: () => Promise<unknown>, done?: { title: string; description?: string }) => {
    submit(async () => {
      try {
        onChange(readAdjustment(await send()))
        if (done) notify(done)
      } catch (cause) {
        onStale()
        throw cause
      }
    })
  }
  const alert = error ? <FormAlert>{error.message}</FormAlert> : null

  if (reviewing) {
    return (
      <Card flush title="Vista previa" description={summary(adjustment)}>
        <LinesView lines={lines} applied={false} />
        <div className={styles.review}>
          {alert}
          {blocked ? <FormAlert>Hay productos que no se pueden aplicar. Vuelve a anotarlos o quítalos.</FormAlert> : null}
          <p>
            {request.reason === 'carga_inicial' ? 'Los productos que no anotaste seguirán «Sin dato». ' : null}
            Al presentarla ya no podrás cambiarla, y las existencias seguirán igual hasta que otra persona la autorice.
          </p>
          <div className={styles.actions}>
            <Button
              onClick={() => {
                setReviewing(false)
              }}
            >
              Seguir anotando
            </Button>
            <Button
              variant="primary"
              disabled={busy || blocked}
              onClick={() => {
                act(() => api.post(`${base}/submit`), { title: 'Solicitud presentada', description: 'Espera la autorización de otra persona.' })
              }}
            >
              Presentar para autorización
            </Button>
          </div>
        </div>
      </Card>
    )
  }

  return (
    <Card flush title={request.reason === 'error_registro' ? 'Movimientos por corregir' : request.reason === 'merma' || request.reason === 'deterioro' ? 'Productos afectados' : 'Conteo físico'} description="Cada producto queda guardado al anotarlo.">
      <div className={styles.section}>
        {alert}
        <LineForm adjustment={adjustment} onSaved={onChange} />
      </div>
      {lines.length > 0 ? (
        <LinesView
          lines={lines}
          applied={false}
          onRemove={(line) => {
            act(() => api.delete(`${base}/lines/${line.productId}`))
          }}
        />
      ) : null}
      <div className={styles.review}>
        <div className={styles.actions}>
          <Button
            variant="danger"
            disabled={busy}
            onClick={() => {
              setDiscarding(true)
            }}
          >
            Descartar
          </Button>
          <Button
            variant="primary"
            disabled={busy || lines.length === 0}
            onClick={() => {
              // Se vuelve a leer: pudo haber movimientos mientras se contaba.
              onStale()
              setReviewing(true)
            }}
          >
            Ver vista previa
          </Button>
        </div>
      </div>
      <Dialog
        open={discarding}
        onOpenChange={setDiscarding}
        title="Descartar el borrador"
        description="No se podrá presentar después. Las existencias no cambian."
        footer={
          <>
            <Button
              onClick={() => {
                setDiscarding(false)
              }}
            >
              Volver
            </Button>
            <Button
              variant="danger"
              onClick={() => {
                setDiscarding(false)
                act(() => api.post(`${base}/discard`), { title: 'Borrador descartado' })
              }}
            >
              Descartar borrador
            </Button>
          </>
        }
      >
        <p>{lines.length === 0 ? 'Todavía no tiene productos.' : `Se dejará de lado lo anotado en ${pluralize(lines.length, 'producto', 'productos')}.`}</p>
      </Dialog>
    </Card>
  )
}
