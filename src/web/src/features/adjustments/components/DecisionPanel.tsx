import { useRef, useState } from 'react'
import { Button, Card, Dialog, FormAlert, Textarea, useToast } from '@/design-system'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { ApiError, api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { pluralize } from '@/shared/lib/plural'
import { readAdjustment } from '../domain/model'
import type { AdjustmentDetail } from '../domain/model'
import styles from '../Adjustments.module.css'

/** Autorizar aplica la solicitud en el momento y no se deshace; por eso se confirma. Rechazar exige decir por qué. */
export function DecisionPanel({ adjustment, onDecided, onStale }: { adjustment: AdjustmentDetail; onDecided: (saved: AdjustmentDetail) => void; onStale: () => void }) {
  const { reload } = useCatalog()
  const { notify } = useToast()
  const { busy, error, submit } = useSubmit()
  const formRef = useRef<HTMLDivElement>(null)
  const [note, setNote] = useState('')
  const [missing, setMissing] = useState(false)
  const [confirming, setConfirming] = useState(false)
  const { request, lines } = adjustment
  const blocked = lines.filter((line) => line.problem !== null).length

  const decide = (action: 'authorize' | 'reject') => {
    setConfirming(false)
    submit(async () => {
      try {
        const saved = readAdjustment(await api.post(`/stock-adjustments/${request.id}/${action}`, { note: note.trim() || null }))
        reload()
        notify(action === 'authorize' ? { title: 'Solicitud autorizada', description: 'Las existencias ya están actualizadas.' } : { title: 'Solicitud rechazada', description: 'No cambió ninguna existencia.' })
        onDecided(saved)
      } catch (cause) {
        // Otra persona la decidió o hubo un movimiento: se muestra el estado vigente junto al aviso.
        if (cause instanceof ApiError && cause.status === 409) onStale()
        throw cause
      }
    })
  }

  return (
    <Card title="Decisión" description="Revisa los productos antes de decidir.">
      <div ref={formRef} className={styles.form}>
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        {blocked > 0 ? <FormAlert>{pluralize(blocked, 'producto impide', 'productos impiden')} aplicar la solicitud. Recházala para que se vuelva a preparar.</FormAlert> : null}
        <Textarea
          label="Observación"
          hint="Obligatoria para rechazar."
          maxLength={500}
          value={note}
          error={missing && !note.trim() ? 'Explica por qué rechazas la solicitud.' : error?.fields.note}
          onChange={(event) => {
            setNote(event.target.value)
          }}
        />
        <div className={styles.actions}>
          <Button
            variant="danger"
            disabled={busy}
            onClick={() => {
              if (note.trim()) decide('reject')
              else {
                setMissing(true)
                formRef.current?.querySelector('textarea')?.focus()
              }
            }}
          >
            Rechazar
          </Button>
          <Button
            variant="primary"
            disabled={busy || blocked > 0}
            onClick={() => {
              setConfirming(true)
            }}
          >
            Autorizar
          </Button>
        </div>
      </div>
      <Dialog
        open={confirming}
        onOpenChange={setConfirming}
        title="Autorizar y aplicar"
        description={`Se actualizarán las existencias de ${pluralize(lines.length, 'producto', 'productos')}. No se puede deshacer: un error se corrige con otra solicitud.`}
        footer={
          <>
            <Button
              onClick={() => {
                setConfirming(false)
              }}
            >
              Volver
            </Button>
            <Button
              variant="primary"
              onClick={() => {
                decide('authorize')
              }}
            >
              Autorizar y aplicar
            </Button>
          </>
        }
      >
        <p>Quedará registrado que la autorizaste tú y que la solicitó {request.requestedBy}.</p>
      </Dialog>
    </Card>
  )
}
