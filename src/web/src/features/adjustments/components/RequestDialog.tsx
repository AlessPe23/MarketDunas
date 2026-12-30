import { useId, useRef, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, Dialog, FormAlert, Input, Select, Textarea } from '@/design-system'
import { api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { REASONS, REASON_HELP, REASON_LABEL, isCount, isLoss, readAdjustment } from '../domain/model'
import type { AdjustmentDetail, Reason } from '../domain/model'
import styles from '../Adjustments.module.css'

interface RequestDialogProps {
  /** Borrador que se edita; sin él, se crea uno. */
  current?: AdjustmentDetail
  reason?: Reason
  onClose: () => void
  onSaved: (saved: AdjustmentDetail) => void
}

/** Datos generales de la solicitud: motivo, planilla y observación. Los productos se anotan después y se guardan uno a uno. */
export function RequestDialog({ current, reason: initial, onClose, onSaved }: RequestDialogProps) {
  const formId = useId()
  const formRef = useRef<HTMLFormElement>(null)
  // El mismo identificador en cada reintento: si el primer envío llegó, el servidor devuelve ese borrador.
  const [clientRequestId] = useState(() => crypto.randomUUID())
  const { busy, error, submit } = useSubmit()
  const [reason, setReason] = useState<Reason>(current?.request.reason ?? initial ?? 'diferencia_conteo')
  const [reference, setReference] = useState(current?.request.documentReference ?? '')
  const [notes, setNotes] = useState(current?.request.notes ?? '')
  const [submitted, setSubmitted] = useState(false)
  const needsReference = reason === 'carga_inicial'
  const needsNotes = isLoss(reason)
  const problems = {
    reference: needsReference && !reference.trim() ? 'Escribe el número o nombre de la planilla del conteo.' : undefined,
    notes: needsNotes && !notes.trim() ? 'Explica qué pasó y cómo se comprobó.' : undefined,
  }
  const save = current ? 'Guardar cambios' : 'Continuar'

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (problems.reference ?? problems.notes) {
      formRef.current?.querySelector<HTMLElement>(problems.reference ? 'input' : 'textarea')?.focus()
      return
    }
    const header = { documentReference: reference.trim() || null, notes: notes.trim() || null }
    submit(async () => {
      onSaved(readAdjustment(current ? await api.put(`/stock-adjustments/${current.request.id}`, { ...header, version: current.version }) : await api.post('/stock-adjustments', { ...header, clientRequestId, reason })))
    })
  }

  return (
    <Dialog
      open
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      title={current ? 'Editar datos de la solicitud' : 'Nueva solicitud'}
      description={current ? undefined : 'Se guarda como borrador. Las existencias cambian solo cuando otra persona la autoriza.'}
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            {busy ? 'Guardando…' : save}
          </Button>
        </>
      }
    >
      <form ref={formRef} id={formId} noValidate onSubmit={send} className={styles.form}>
        {error ? <FormAlert>{error.message}</FormAlert> : null}
        {current ? null : (
          <Select
            label="Motivo"
            hint={REASON_HELP[reason]}
            value={reason}
            onChange={(event) => {
              setReason(event.target.value as Reason)
            }}
          >
            {REASONS.map((value) => (
              <option key={value} value={value}>
                {REASON_LABEL[value]}
              </option>
            ))}
          </Select>
        )}
        <Input
          label={isCount(reason) ? 'Planilla del conteo' : 'Documento de referencia'}
          hint={needsReference ? 'Con qué nombre o número se archiva.' : 'Opcional.'}
          autoComplete="off"
          maxLength={50}
          value={reference}
          error={submitted ? (problems.reference ?? error?.fields.documentReference) : undefined}
          onChange={(event) => {
            setReference(event.target.value)
          }}
        />
        <Textarea
          label="Observación"
          hint={needsNotes ? 'Obligatoria: una pérdida se registra solo con la causa comprobada.' : 'Opcional.'}
          maxLength={500}
          value={notes}
          error={submitted ? (problems.notes ?? error?.fields.notes) : undefined}
          onChange={(event) => {
            setNotes(event.target.value)
          }}
        />
      </form>
    </Dialog>
  )
}
