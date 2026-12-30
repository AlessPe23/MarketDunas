import { useId, useRef, useState } from 'react'
import type { SubmitEvent } from 'react'
import { Button, Dialog, FormAlert, IconButton, Input, Select, useToast } from '@/design-system'
import { Trash2 } from '@/design-system/icons'
import { useCatalog } from '@/features/catalog/state/catalogContext'
import { ApiError, api } from '@/shared/api/client'
import { useSubmit } from '@/shared/api/useSubmit'
import { pluralize } from '@/shared/lib/plural'
import type { InventoryItem } from '../domain/model'
import { quantityError } from '../domain/quantity'
import { ProductPicker } from './ProductPicker'
import styles from './ReceiptDialog.module.css'

const REFERENCE_LENGTH = 50
const NO_INITIAL_LOAD = 'Está «Sin dato»: necesita su carga inicial antes de recibir entradas.'

/** Registro de mercadería recibida. El servidor aumenta las existencias y guarda un movimiento por producto. */
export function ReceiptDialog({ initial, onClose, onSaved }: { initial: InventoryItem | null; onClose: () => void; onSaved: () => void }) {
  const { catalog, activeItems, reload } = useCatalog()
  const { notify } = useToast()
  const formId = useId()
  const formRef = useRef<HTMLFormElement>(null)
  // El mismo identificador en cada reintento: si el primer envío sí llegó, el servidor no registra la entrada dos veces.
  const [clientRequestId] = useState(() => crypto.randomUUID())
  const { busy, error, submit } = useSubmit()
  const [supplierId, setSupplierId] = useState(initial?.supplier?.isActive ? String(initial.supplier.id) : '')
  const [reference, setReference] = useState('')
  const [lines, setLines] = useState<readonly { item: InventoryItem; quantity: string }[]>(initial ? [{ item: initial, quantity: '' }] : [])
  const [submitted, setSubmitted] = useState(false)
  const problems = lines.map((line) => (line.item.stock === null ? NO_INITIAL_LOAD : quantityError(line.quantity, line.item.unit)))
  const chosen = new Set(lines.map((line) => line.item.id))

  const send = (event: SubmitEvent) => {
    event.preventDefault()
    setSubmitted(true)
    const first = problems.findIndex(Boolean)
    if (first >= 0) formRef.current?.querySelectorAll<HTMLElement>('[data-quantity]')[first]?.focus()
    if (first >= 0 || lines.length === 0) return
    submit(async () => {
      try {
        await api.post('/goods-receipts', {
          clientRequestId,
          supplierId: supplierId ? Number(supplierId) : null,
          documentReference: reference.trim() || null,
          lines: lines.map((line) => ({ productId: line.item.id, quantity: line.quantity.trim() })),
        })
      } catch (cause) {
        // Un producto pudo cambiar mientras se llenaba el formulario.
        if (cause instanceof ApiError && cause.code === 'receipt_rejected') reload()
        throw cause
      }
      reload()
      onSaved()
      notify({ title: 'Entrada registrada', description: `${pluralize(lines.length, 'producto actualizó', 'productos actualizaron')} su existencia.` })
      onClose()
    })
  }

  return (
    <Dialog
      open
      wide
      onOpenChange={(open) => {
        if (!open) onClose()
      }}
      title="Registrar entrada"
      description="Anota solo la mercadería que ya recibiste. Las existencias aumentan al guardar."
      footer={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" type="submit" form={formId} disabled={busy}>
            {busy ? 'Guardando…' : 'Registrar entrada'}
          </Button>
        </>
      }
    >
      <form ref={formRef} id={formId} noValidate onSubmit={send} className={styles.form}>
        {error ? <FormAlert>{error.message}</FormAlert> : submitted && lines.length === 0 ? <FormAlert>Agrega al menos un producto.</FormAlert> : null}
        <div className={styles.head}>
          <Select
            label="Proveedor"
            value={supplierId}
            error={error?.fields.supplierId}
            onChange={(event) => {
              setSupplierId(event.target.value)
            }}
          >
            <option value="">Sin indicar</option>
            {catalog.suppliers
              .filter((supplier) => supplier.isActive)
              .map((supplier) => (
                <option key={supplier.id} value={supplier.id}>
                  {supplier.name}
                </option>
              ))}
          </Select>
          <Input
            label="Documento de referencia"
            hint="Opcional: número de guía o factura."
            autoComplete="off"
            maxLength={REFERENCE_LENGTH}
            value={reference}
            onChange={(event) => {
              setReference(event.target.value)
            }}
          />
        </div>
        <ProductPicker
          label="Agregar producto"
          action="Agregar"
          items={activeItems}
          exclude={chosen}
          onPick={(item) => {
            setLines((current) => [...current, { item, quantity: '' }])
            // El campo existe después de pintar la nueva línea.
            requestAnimationFrame(() => {
              ;[...(formRef.current?.querySelectorAll<HTMLElement>('[data-quantity]') ?? [])].at(-1)?.focus()
            })
          }}
        />
        {lines.length > 0 ? (
          <ul role="list" className={styles.lines} aria-label="Productos de la entrada">
            {lines.map(({ item, quantity }, index) => (
              <li key={item.id}>
                <div className={styles.product}>
                  <strong>{item.name}</strong>
                  <span>{item.code}</span>
                </div>
                <Input
                  data-quantity
                  label={`Cantidad (${item.unit.symbol})`}
                  aria-label={`Cantidad de ${item.name} (${item.unit.symbol})`}
                  inputMode="decimal"
                  autoComplete="off"
                  value={quantity}
                  error={item.stock === null ? NO_INITIAL_LOAD : submitted ? (problems[index] ?? error?.fields[`lines[${index}].quantity`] ?? error?.fields[`lines[${index}].productId`]) : undefined}
                  onChange={(event) => {
                    const { value } = event.target
                    setLines((current) => current.map((line) => (line.item.id === item.id ? { ...line, quantity: value } : line)))
                  }}
                />
                <IconButton
                  label={`Quitar ${item.name}`}
                  icon={<Trash2 size={16} />}
                  onClick={() => {
                    setLines((current) => current.filter((line) => line.item.id !== item.id))
                  }}
                />
              </li>
            ))}
          </ul>
        ) : null}
      </form>
    </Dialog>
  )
}
