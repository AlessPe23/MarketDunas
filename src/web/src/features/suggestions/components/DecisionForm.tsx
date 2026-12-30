import { useId, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, FormAlert, IconButton, Input, Textarea, useToast } from '@/design-system'
import { Check, Info, Minus, PencilLine, Plus, X } from '@/design-system/icons'
import { withUnit } from '@/features/inventory/domain/quantity'
import { useSubmit } from '@/shared/api/useSubmit'
import { cx } from '@/shared/lib/cx'
import { fromScaled, toScaled } from '@/shared/lib/decimal'
import { quantityError, STATUS_LABEL } from '../domain/model'
import type { Outcome, Suggestion } from '../domain/model'
import { useSuggestions } from '../state/suggestionsContext'
import styles from './DecisionForm.module.css'

const OPTIONS: readonly { value: Outcome; label: string; help: string; icon: typeof Check }[] = [
  { value: 'accepted', label: 'Aceptar', help: 'Usar la cantidad sugerida', icon: Check },
  { value: 'modified', label: 'Modificar cantidad', help: 'Definir otra cantidad', icon: PencilLine },
  { value: 'rejected', label: 'Rechazar', help: 'No comprar por ahora', icon: X },
]
const CONFIRM: Record<Outcome, string> = { accepted: 'Confirmar aceptación', modified: 'Confirmar cantidad', rejected: 'Confirmar rechazo' }

/** Decisión sobre una sugerencia. Se registra dentro del sistema: no emite órdenes ni contacta al proveedor. */
export function DecisionForm({ suggestion, onDecided }: { suggestion: Suggestion; onDecided: () => void }) {
  const { decide } = useSuggestions()
  const { notify } = useToast()
  const { busy, error: failure, submit: send } = useSubmit()
  const name = useId()
  const [outcome, setOutcome] = useState<Outcome | null>(null)
  const [quantity, setQuantity] = useState(suggestion.suggestedQuantity ?? '')
  const [note, setNote] = useState('')
  const [submitted, setSubmitted] = useState(false)
  const { product, suggestedQuantity: suggested } = suggestion
  // Sin una cantidad propuesta no hay nada que aceptar: se define una o se rechaza.
  const options = OPTIONS.filter((option) => suggested !== null || option.value !== 'accepted')
  const { unit } = product
  const error = outcome === 'modified' ? quantityError(quantity, unit, suggested) : undefined

  const step = (delta: bigint) => {
    const next = (toScaled(quantity, 3) ?? 0n) + delta * 1000n
    setQuantity(fromScaled(next > 0n ? next : 0n, 3))
  }

  const submit = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (!outcome || error) return
    const final = outcome === 'modified' ? quantity.trim() : null
    send(async () => {
      await decide(suggestion.id, outcome, final, note.trim() || null)
      const approved = outcome === 'accepted' ? suggested : final
      notify({ title: `Sugerencia ${STATUS_LABEL[outcome].toLowerCase()}`, description: approved === null ? product.name : `${product.name}: ${withUnit(approved, unit)} como referencia.` })
      onDecided()
    })
  }

  return (
    <form noValidate onSubmit={submit} className={styles.form}>
      <fieldset className={styles.options}>
        <legend className="sr-only">Decisión</legend>
        {options.map(({ value, label: base, help, icon: Icon }) => {
          const label = value === 'modified' && suggested === null ? 'Definir cantidad' : base
          return (
          <label key={value} className={cx(styles.option, styles[value])}>
            <input
              type="radio"
              name={name}
              value={value}
              aria-label={label}
              checked={outcome === value}
              onChange={() => {
                setOutcome(value)
                setSubmitted(false)
              }}
            />
            <span className={styles.optionIcon} aria-hidden="true">
              <Icon size={18} />
            </span>
            <span>
              <span className={styles.optionLabel}>{label}</span>
              <span className={styles.optionHelp}>{value === 'accepted' && suggested !== null ? `${withUnit(suggested, unit)}, lo sugerido` : value === 'modified' && suggested === null ? 'Anotar cuánto comprar' : help}</span>
            </span>
          </label>
          )
        })}
      </fieldset>
      {submitted && !outcome ? (
        <p className={styles.error} role="alert">
          Elige una opción para continuar.
        </p>
      ) : null}
      {outcome === 'modified' ? (
        <div className={styles.quantity}>
          <IconButton
            variant="secondary"
            label="Restar uno"
            icon={<Minus size={16} />}
            onClick={() => {
              step(-1n)
            }}
          />
          <Input
            label={`Cantidad (${unit.symbol})`}
            inputMode="decimal"
            autoComplete="off"
            value={quantity}
            hint={suggested === null ? undefined : `Sugerido: ${withUnit(suggested, unit)}`}
            error={submitted ? error : undefined}
            onChange={(event) => {
              setQuantity(event.target.value)
            }}
          />
          <IconButton
            variant="secondary"
            label="Sumar uno"
            icon={<Plus size={16} />}
            onClick={() => {
              step(1n)
            }}
          />
        </div>
      ) : null}
      {outcome ? (
        <Textarea
          label={outcome === 'accepted' ? 'Comentario (opcional)' : 'Motivo (opcional)'}
          rows={2}
          maxLength={200}
          placeholder={outcome === 'rejected' ? 'Ejemplo: ya hay mercadería por recibir' : 'Ejemplo: se espera más venta por feriado'}
          value={note}
          onChange={(event) => {
            setNote(event.target.value)
          }}
        />
      ) : null}
      {failure ? <FormAlert>{failure.message}</FormAlert> : null}
      <Button type="submit" variant="primary" className={styles.submit} disabled={busy}>
        {busy ? 'Guardando…' : outcome ? CONFIRM[outcome] : 'Confirmar decisión'}
      </Button>
      <p className={styles.reference}>
        <Info size={16} aria-hidden="true" />
        La cantidad aprobada es una referencia para tu compra. MarketDunas no envía pedidos al proveedor.
      </p>
    </form>
  )
}
